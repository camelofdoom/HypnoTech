using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using HtmlAgilityPack;
using HypnoTech.Cms.Services;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Demo.Models;
using HypnoTech.Common.Dal.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

internal static class DiscoveryChecks
{
    public static async Task VerifyAsync(Uri address, IServiceProvider services, IServiceProvider admin, CancellationToken token)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = address };
        client.DefaultRequestHeaders.Host = "localhost:5100";
        const string origin = "http://localhost:5100";
        const string current = "/articles/a-new-season-after-dark";
        const string id = "64b100000000000000000001";
        var scope = new RouteScope("localhost", "/articles", "en");
        var routes = new PublicRoutes(services.GetRequiredService<IPublicRouteRepository>());
        string[] old = ["/articles/first", "/articles/parent/second", "/articles/parent/a-new-season-after-dark"];
        await routes.UpdateAsync(scope, (batch, _) =>
        {
            foreach (var path in old.Append(current))
            {
                batch.Set(new(id, path, SlugMode.Manual));
            }
            batch.Set(new("missing", "/articles/former"));
            batch.Set(new("missing", "/articles/inside-the-listening-room", SlugMode.Manual));
            return Task.CompletedTask;
        }, token);

        foreach (var path in old)
        {
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Head })
            {
                using var request = new HttpRequestMessage(method, path + "?utm_source=ignored");
                request.Headers.TryAddWithoutValidation("X-Partial-Request", "");
                using var redirect = await client.SendAsync(request, token);
                Assert.Equal(HttpStatusCode.MovedPermanently, redirect.StatusCode);
                Assert.Equal(current, redirect.Headers.Location.OriginalString);
            }
        }
        using var missing = await client.GetAsync("/articles/former", token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var post = await client.PostAsync(old[0], null, token);
        Assert.Null(post.Headers.Location);
        var robots = await client.GetStringAsync("/robots.txt", token);
        Assert.Equal($"User-agent: *\nSitemap: {origin}/sitemap.xml\n", robots);
        var paths = await ReadIndexAsync(client, token);
        Assert.Contains(origin + current, paths);
        Assert.Contains(origin + "/shop/lantern-house-risograph", paths);
        foreach (var location in paths)
        {
            Assert.StartsWith(origin + "/", location);
            var path = new Uri(location).PathAndQuery;
            Assert.DoesNotContain("?", path);
            Assert.DoesNotContain(path, old);
            Assert.DoesNotContain("checkout", path, StringComparison.OrdinalIgnoreCase);
            var html = new HtmlDocument();
            html.LoadHtml(await client.GetStringAsync(path, token));
            Assert.Equal(location, html.DocumentNode.SelectSingleNode("//link[@rel='canonical']").Attributes["href"].Value);
        }

        await routes.UpdateAsync(scope, (batch, _) =>
        {
            batch.Retire(id);
            return Task.CompletedTask;
        }, token);
        using var retired = await client.GetAsync(old[0], token);
        Assert.Equal(HttpStatusCode.NotFound, retired.StatusCode);
        Assert.DoesNotContain(origin + current, await ReadIndexAsync(client, token));
        await routes.UpdateAsync(scope, (batch, _) =>
        {
            batch.Set(new(id, current));
            return Task.CompletedTask;
        }, token);
        Assert.Equal(paths, await ReadIndexAsync(client, token));

        // Exercise the same CMS pipeline an approved rename would use, with the real legacy BSON.
        using var serviceScope = admin.CreateScope();
        var provider = serviceScope.ServiceProvider;
        string approved = null;
        var policy = new CmsSlugPolicy<Article>(scope, item => item.Slug, (item, value) => item.Slug = value)
        {
            ReviewedSlug = _ => approved
        };
        var writer = new CmsRouteWriter<Article>(provider.GetRequiredService<IPublicRouteRepository>(), policy);
        var cms = ActivatorUtilities.CreateInstance<CmsService<Article>>(provider, (object)new[] { writer });
        var article = await cms.GetByIdAsync(id, token);
        article.Title = "A title correction";
        await cms.EditAsync(article, [], [], [], token);
        Assert.Equal(current, "/articles/" + article.Slug);
        foreach (var slug in new[] { "winter", "spring" })
        {
            approved = slug;
            await cms.EditAsync(article, [], [], [], token);
            Assert.Equal(slug, (await cms.GetByIdAsync(id, token)).Slug);
        }
        foreach (var path in old.Append(current).Append("/articles/winter"))
        {
            using var redirect = await client.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.MovedPermanently, redirect.StatusCode);
            Assert.Equal("/articles/spring", redirect.Headers.Location.OriginalString);
        }
        var refreshed = await ReadIndexAsync(client, token, expectModification: true);
        Assert.Contains(origin + "/articles/spring", refreshed);
        Assert.DoesNotContain(origin + current, refreshed);
        await SeoChecks.VerifyAsync(provider, client, id, token);
    }

    private static async Task<List<string>> ReadIndexAsync(HttpClient client, CancellationToken token, bool expectModification = false)
    {
        XNamespace sitemap = "http://www.sitemaps.org/schemas/sitemap/0.9";
        XNamespace images = "http://www.google.com/schemas/sitemap-image/1.1";
        var index = XDocument.Parse(await client.GetStringAsync("/sitemap.xml", token));
        Assert.Equal(sitemap + "sitemapindex", index.Root.Name);
        var locations = new List<string>();
        var hasImages = false;
        var changed = new List<string>();
        foreach (var part in index.Root.Elements(sitemap + "sitemap"))
        {
            var link = new Uri(part.Element(sitemap + "loc").Value);
            var file = XDocument.Parse(await client.GetStringAsync(link.PathAndQuery, token));
            Assert.InRange(file.Root.Elements(sitemap + "url").Count(), 1, 3);
            changed.AddRange(file.Descendants(sitemap + "url").Where(url => url.Element(sitemap + "lastmod") != null)
                .Select(url => new Uri(url.Element(sitemap + "loc").Value).AbsolutePath));
            hasImages |= file.Descendants(images + "loc").Any();
            locations.AddRange(file.Descendants(sitemap + "loc").Select(node => node.Value));
        }
        Assert.Equal(expectModification ? new[] { "/", "/articles", "/articles/spring" } : [], changed.Order().ToArray());
        Assert.True(hasImages);
        Assert.Equal(locations.Count, locations.Distinct().Count());
        return locations;
    }
}
