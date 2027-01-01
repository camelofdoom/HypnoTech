using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using HtmlAgilityPack;
using HypnoTech.Cms.Services.Interfaces;
using HypnoTech.Common.Dal.Routing;
using HypnoTech.Demo.Models;
using HypnoTech.Media.Frontend;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

internal static class SeoChecks
{
    internal static async Task VerifyAsync(IServiceProvider services, HttpClient client, string id, CancellationToken token)
    {
        const string path = "/articles/spring";
        const string other = "/articles/inside-the-listening-room";
        var cms = services.GetRequiredService<ICmsService<Article>>();
        var article = await cms.GetByIdAsync(id, token);
        var publication = article.PublishedAt;
        var before = article.Seo;
        Assert.Null(before.CreatedUtc);
        Assert.NotNull(before.ModifiedUtc);

        // Ignore client attempts to rewrite dates and dimensions. An unchanged submission is a no-op.
        article.Seo = new() { CreatedUtc = DateTime.UnixEpoch, ModifiedUtc = DateTime.UnixEpoch, Width = 23, Height = 10 };
        await cms.EditAsync(article, [], [], [], token);
        article = await cms.GetByIdAsync(id, token);
        Assert.Equal(before, article.Seo);
        Assert.Equal(publication, article.PublishedAt);

        var second = await cms.GetByIdAsync("64b100000000000000000002", token);
        article.Seo = new() { Title = second.Title, Description = second.Summary };
        var duplicate = await cms.ValidateAsync(article, true, [], token);
        Assert.True(duplicate.IsValid);
        Assert.Equal(2, duplicate.Form.Seo.Preview.Warnings.Count);
        article.Seo.Title = new string('x', 56);
        var lengthy = await cms.ValidateAsync(article, true, [], token);
        Assert.True(lengthy.IsValid);
        Assert.Contains(lengthy.Form.Seo.Preview.Warnings, text => text.Contains("shorter"));
        article.Seo = new() { Description = "<script>ignored</script>" };
        Assert.Contains((await cms.ValidateAsync(article, true, [], token)).Form.Seo.Preview.Warnings,
            warning => warning.Contains("no description"));

        foreach (var invalid in new[] { "/articles/missing", "//other.test", "https://other.test/", "/admin", path })
        {
            article.Seo.CanonicalUrl = invalid;
            var rejected = await cms.ValidateAsync(article, true, [], token);
            Assert.False(rejected.IsValid);
            Assert.NotNull(rejected.Form.Seo.Error);
        }
        await Assert.ThrowsAsync<RouteConflictException>(() => cms.EditAsync(article, [], [], [], token));
        article.Seo = new() { SocialImagePath = "https://unknown.test/unsafe.png" };
        Assert.False((await cms.ValidateAsync(article, true, [], token)).IsValid);

        article.Seo = new()
        {
            Title = "Evening",
            Description = "House &amp; sky",
            Decorative = true,
            ImageAlt = "Discard",
            SocialImagePath = DemoSeo.PreviewImages[0].Path,
            SocialAlt = "Lights on stage",
            Caption = "Opening night"
        };
        var preview = (await cms.ValidateAsync(article, true, [], token)).Form.Seo.Preview;
        await cms.EditAsync(article, [], [], [], token);
        article = await cms.GetByIdAsync(id, token);
        Assert.Equal("", article.Images(article.HeroImagePath, DemoSeo.PreviewImages).Hero.Alt);
        Assert.Equal(before.ListingModifiedUtc, article.Seo.ListingModifiedUtc);
        var page = new HtmlDocument();
        page.LoadHtml(await client.GetStringAsync(path, token));
        string Meta(string key) => HtmlEntity.DeEntitize(page.DocumentNode
            .SelectSingleNode($"//meta[@property='{key}' or @name='{key}']").Attributes["content"].Value);
        Assert.Equal(preview.Title, Meta("og:title"));
        Assert.Equal(preview.Description, Meta("Description"));
        Assert.EndsWith(DemoSeo.PreviewImages[0].Path, Meta("og:image"));
        Assert.Equal("Lights on stage", Meta("og:image:alt"));
        Assert.Equal(publication, DateTimeOffset.Parse(Meta("article:published_time"), CultureInfo.InvariantCulture).UtcDateTime);
        Assert.Equal(article.Seo.ModifiedUtc,
            DateTimeOffset.Parse(Meta("article:modified_time"), CultureInfo.InvariantCulture).UtcDateTime);
        var entry = await SitemapEntryAsync(client, path, token);
        Assert.Contains(DemoSeo.PreviewImages[0].Path, entry.Value);
        Assert.Equal(article.Seo.ModifiedUtc, (DateTime)entry.Elements().Single(e => e.Name.LocalName == "lastmod"));

        article.Seo = new() { CanonicalUrl = other };
        Assert.True((await cms.ValidateAsync(article, true, [], token)).IsValid);
        await cms.EditAsync(article, [], [], [], token);
        page.LoadHtml(await client.GetStringAsync(path, token));
        Assert.EndsWith(other, Meta("og:url"));
        Assert.Null(await SitemapEntryAsync(client, path, token));
        article.Seo = new() { NoIndex = true };
        await cms.EditAsync(article, [], [], [], token);
        page.LoadHtml(await client.GetStringAsync(path, token));
        Assert.Equal("noindex", Meta("robots"));
        Assert.EndsWith(path, Meta("og:url"));
        Assert.Null(await SitemapEntryAsync(client, path, token));

        var draft = new Article
        {
            Title = "New story",
            Body = "First draft",
            Summary = "New story summary",
            PublishedAt = publication,
            HeroImagePath = "/Images/DemoArticles/new-story.png",
            Seo = new() { CreatedUtc = DateTime.UnixEpoch }
        };
        await cms.AddAsync(draft, [], [], token);
        var saved = await cms.GetByIdAsync(draft.Id, token);
        Assert.NotNull(saved.Seo.CreatedUtc);
        Assert.NotEqual(DateTime.UnixEpoch, saved.Seo.CreatedUtc);
        Assert.Equal(saved.Seo.CreatedUtc, saved.Seo.ModifiedUtc);
        Assert.Equal(publication, saved.PublishedAt);
        await cms.RemoveAsync(saved.Id, token);
    }

    private static async Task<XElement> SitemapEntryAsync(HttpClient client, string path, CancellationToken token)
    {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var index = XElement.Parse(await client.GetStringAsync("/sitemap.xml", token));
        foreach (var url in index.Descendants(ns + "loc"))
        {
            var part = XElement.Parse(await client.GetStringAsync(new Uri(url.Value).PathAndQuery, token));
            var entry = part.Elements(ns + "url").SingleOrDefault(x => new Uri(x.Element(ns + "loc").Value).AbsolutePath == path);
            if (entry != null)
            {
                return entry;
            }
        }
        return null;
    }
}
