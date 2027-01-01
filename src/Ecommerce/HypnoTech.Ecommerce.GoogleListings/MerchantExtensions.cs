using System;
using System.Linq;
using System.Xml.Linq;
using HypnoTech.Frontend.Metadata;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Ecommerce.GoogleListings;

public static class MerchantExtensions
{
    public static IServiceCollection AddGoogleListings(this IServiceCollection services, Action<MerchantOptions> configure)
    {
        var options = new MerchantOptions();
        configure(options);
        if (string.IsNullOrWhiteSpace(options.Seller) || options.ProductPath == null ||
            options.Markets.Count == 0 || !MerchantProjection.ValidText(options.Seller, options.ReturnPolicyLabel) ||
            options.ReturnPolicyLabel?.Length > 20)
        {
            throw new ArgumentException("Configure a seller, product routes, markets and a valid optional returns label.");
        }

        if (options.FeedPath != null && (!LocalPath(options.FeedPath) || !LocalPath(options.ShopPath)))
        {
            throw new ArgumentException("The feed and shop must use local paths.");
        }

        if (options.Markets.Select(m => m.Country).Distinct().Count() != options.Markets.Count ||
            options.Markets.Any(m => m.Country?.Length != 2 || !m.Country.All(char.IsAsciiLetterUpper) ||
                !MerchantProjection.ValidText(m.Service) ||
                m.Days is { } d && (d.MinHandling < 0 || d.MinTransit < 0 ||
                    d.MaxHandling < d.MinHandling || d.MaxTransit < d.MinTransit)))
        {
            throw new ArgumentException("Configure unique two-letter markets and valid delivery ranges.");
        }

        services.AddSingleton(options);
        services.AddScoped<MerchantCatalogue>();
        return services;
    }

    private static bool LocalPath(string path) => path is { Length: > 1 } && path.StartsWith('/') &&
        !path.StartsWith("//", StringComparison.Ordinal) && path.IndexOfAny(['?', '#', '\\']) < 0;

    public static IApplicationBuilder UseGoogleMerchantFeed(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices.GetRequiredService<MerchantOptions>();
        if (options.FeedPath == null)
        {
            return app;
        }

        return app.Use(async (context, next) =>
        {
            var request = context.Request;
            var response = context.Response;
            if (request.Path != options.FeedPath)
            {
                await next(context);
                return;
            }

            response.Headers.CacheControl = "no-store";
            var catalogue = context.RequestServices.GetRequiredService<MerchantCatalogue>();
            if (!catalogue.CanPublish(request))
            {
                response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
            {
                response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                response.Headers.Allow = "GET, HEAD";
                return;
            }

            response.ContentType = "application/xml; charset=utf-8";
            if (HttpMethods.IsHead(request.Method))
            {
                return;
            }

            var urls = context.RequestServices.GetRequiredService<PublicUrls>();
            var report = await catalogue.ReviewAsync(DateTimeOffset.UtcNow, context.RequestAborted);
            var rss = GoogleMerchantFeed.Create(report, options, urls.Absolute(options.ShopPath));
            await response.WriteAsync(rss.ToString(SaveOptions.DisableFormatting), context.RequestAborted);
        });
    }
}
