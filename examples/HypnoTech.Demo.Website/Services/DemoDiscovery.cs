using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using HypnoTech.Common.Discovery;
using HypnoTech.Common.Search;
using HypnoTech.Demo.Models;
using HypnoTech.Media.Frontend;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend;
using HypnoTech.Frontend.Discovery;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Demo.Website.Services;

internal static class DemoDiscovery
{
    public static void AddDemoDiscovery(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPublicDiscovery(options =>
        {
            options.PublishSitemap = configuration.GetValue<bool>("Discovery:PublishSitemap");
            options.RobotsRules = configuration["Discovery:RobotsRules"];
            options.MaxUrls = configuration.GetValue("Discovery:MaxUrls", options.MaxUrls);
            options.Families.Add(new(new("localhost", "/articles", "en"), async (scope, row, token) =>
                (await scope.GetRequiredService<IArticleRepository>().GetBySlugAsync(row.Path["/articles/".Length..], token))?.Id == row.Id));
            options.Families.Add(new(new("localhost", "/events", "en"), async (scope, row, token) =>
                (await scope.GetRequiredService<IEventRepository>().GetBySlugAsync(row.Path["/events/".Length..], token))?.Id == row.Id));
            options.Families.Add(new(new("localhost", "/shop", "en"), async (scope, row, token) =>
                (await scope.GetRequiredService<IMerchRepository>().GetMerchItemAsync(row.Path["/shop/".Length..], token))?.Id == row.Id));
        });
        services.AddScoped<ISitemapProvider, DemoPages>();
        services.AddScoped<ISitemapProvider>(scope =>
        {
            var links = scope.GetRequiredService<LinkGenerator>();
            return new ProductSitemapProvider(scope.GetRequiredService<IMerchRepository>(), item =>
                new(links.GetPathByAction("Details", "Shop", new { slug = item.Slug }), [item.ImagePath]));
        });
    }
}

internal sealed class DemoPages(IArticleRepository articles, IEventRepository events) : ISitemapProvider
{
    public async IAsyncEnumerable<SitemapPage> GetPagesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var path in new[] { "/Artists", "/Events", "/Media", "/Shop" })
        {
            yield return new(path);
        }

        var stories = await articles.GetAllAsync(cancellationToken);
        var ordered = stories.OrderByDescending(item => item.PublishedAt).ToArray();
        yield return new("/", Modified: ordered.Take(2).Max(item => item.Seo?.ListingModifiedUtc));
        for (var page = 1; page <= Math.Max(1, (stories.Count + 9) / 10); page++)
        {
            var changed = ordered.Skip((page - 1) * 10).Take(10).Max(item => item.Seo?.ListingModifiedUtc);
            yield return new("/articles", Modified: changed, PageNumber: page);
        }
        foreach (var article in stories.OrderBy(item => item.Slug, StringComparer.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(article.Slug))
            {
                yield return new("/articles/" + article.Slug, [article.HeroImagePath, article.Images(article.HeroImagePath, DemoSeo.PreviewImages).Share.Path],
                    article.Seo?.LatestChange(), Indexable: article.CanIndex());
            }
        }
        foreach (var item in (await events.GetAllAsync(cancellationToken)).OrderBy(item => item.Slug, StringComparer.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(item.Slug))
            {
                yield return new("/events/" + item.Slug, [item.ImagePath]);
            }
        }
    }
}
