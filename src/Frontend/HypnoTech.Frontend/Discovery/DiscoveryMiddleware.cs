using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dal.Routing;
using HypnoTech.Common.Discovery;
using HypnoTech.Frontend.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Frontend.Discovery;

public static class DiscoveryPipeline
{
    public static IApplicationBuilder UsePublicDiscovery(this IApplicationBuilder app) =>
        app.UseMiddleware<DiscoveryMiddleware>();
}

internal sealed class DiscoveryMiddleware(RequestDelegate next, DiscoveryOptions options,
    PublicUrls urls, SitemapCache cache, IWebHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var path = request.Path.Value ?? "/";
        var token = context.RequestAborted;
        var origin = new Uri(urls.Absolute("/"));
        if ((!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)) ||
            !string.Equals(origin.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(origin.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase) ||
            options.ExcludePath(path))
        {
            await next(context);
            return;
        }

        var families = options.Families.Where(item => string.Equals(item.Scope.Host, origin.Host,
            StringComparison.OrdinalIgnoreCase)).ToArray();
        var services = context.RequestServices;
        var discoveryFile = path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase) ||
            (path.StartsWith("/sitemap", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (discoveryFile && environment.WebRootFileProvider.GetFileInfo(path).Exists)
        {
            await next(context);
            return;
        }
        var sitemap = discoveryFile && options.PublishSitemap && !options.ExcludePath("/sitemap.xml") &&
            !environment.WebRootFileProvider.GetFileInfo("sitemap.xml").Exists;
        if (path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase) && options.RobotsRules != null)
        {
            var text = options.RobotsRules.TrimEnd() + "\n";
            if (sitemap)
            {
                text += "Sitemap: " + urls.Absolute("/sitemap.xml") + "\n";
            }
            await SendAsync(context, "text/plain", Encoding.UTF8.GetBytes(text));
            return;
        }

        if (sitemap && path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
        {
            var versions = new List<long>();
            var histories = new List<RouteBatch>();
            foreach (var family in families)
            {
                var snapshot = await services.GetRequiredService<IPublicRouteRepository>().ReadAsync(family.Scope.Key, token);
                versions.Add(snapshot.Version);
                histories.Add(PublicRoutes.Open(family.Scope, snapshot));
            }
            var documents = await cache.GetAsync(origin.AbsoluteUri, string.Join(',', versions),
                services.GetServices<ISitemapProvider>(), histories, token);
            if (documents.TryGetValue(path, out var xml))
            {
                await SendAsync(context, "application/xml", xml);
                return;
            }
        }

        // Current pages belong to MVC. Only a missing local page needs an alias lookup,
        // before status-code middleware renders the usual error page.
        await next(context);
        // An MVC [HttpGet] template also matches an old slug but rejects HEAD with 405.
        var unmatchedHead = HttpMethods.IsHead(request.Method) &&
            context.Response.StatusCode == StatusCodes.Status405MethodNotAllowed;
        if (context.Response.HasStarted || (context.Response.StatusCode != StatusCodes.Status404NotFound && !unmatchedHead))
        {
            return;
        }
        foreach (var family in families)
        {
            if (!request.Path.StartsWithSegments(family.Scope.Prefix))
            {
                continue;
            }
            var routes = new PublicRoutes(services.GetRequiredService<IPublicRouteRepository>());
            var target = (await routes.ReadAsync(family.Scope, token)).FindByPath(path);
            if (target is not { Published: true } ||
                string.Equals(path, target.Path, StringComparison.OrdinalIgnoreCase) ||
                options.ExcludePath(target.Path))
            {
                continue;
            }

            // Both the stored path and permanent ID must still identify published content.
            if (await family.IsPublishedAsync(services, target, token))
            {
                context.Response.Headers.Remove("Allow");
                context.Response.Redirect(request.PathBase.Add(new PathString(target.Path)).ToUriComponent(), permanent: true);
                return;
            }
        }
    }

    private static async Task SendAsync(HttpContext context, string type, byte[] body)
    {
        context.Response.ContentType = type + "; charset=utf-8";
        context.Response.ContentLength = body.Length;
        context.Response.Headers.CacheControl = "no-cache";
        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await context.Response.Body.WriteAsync(body, context.RequestAborted);
        }
    }
}
