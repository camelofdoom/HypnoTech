using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using HypnoTech.Common.Discovery;
using HypnoTech.Frontend.Discovery;
using HypnoTech.Frontend.Startup;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class DiscoveryTests
{
    [Fact]
    public async Task Sitemap_splits_by_bytes_escapes_text_and_obeys_proxy_and_host_boundaries()
    {
        var pages = new Pages();
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["CanonicalUrl"] = "https://example.test";
        builder.Services.AddPageMetadata(_ => { });
        builder.Services.AddSingleton<ISitemapProvider>(pages);
        builder.Services.AddPublicDiscovery(options =>
        {
            options.MaxBytes = 940;
            options.PublishSitemap = true;
            options.RobotsRules = "User-agent: *\nDisallow: /private";
            options.ExcludePath = path => path.StartsWith("/proxy", StringComparison.OrdinalIgnoreCase);
        });
        await using var app = builder.Build();
        app.UsePublicDiscovery();
        app.Run(context => context.Response.WriteAsync("next", context.RequestAborted));
        var request = ((IApplicationBuilder)app).Build();

        async Task<string> GetAsync(string path, string host = "example.test")
        {
            var http = new DefaultHttpContext { RequestServices = app.Services, RequestAborted = TestContext.Current.CancellationToken };
            http.Request.Scheme = "https";
            http.Request.Host = new HostString(host);
            http.Request.Path = path;
            http.Request.Method = "GET";
            using var body = new MemoryStream();
            http.Response.Body = body;
            await request(http);
            Assert.InRange(body.Length, 1, 940);
            return Encoding.UTF8.GetString(body.ToArray());
        }

        Assert.Equal("next", await GetAsync("/sitemap.xml", "preview.test"));
        Assert.Equal("next", await GetAsync("/robots.txt", "preview.test"));
        Assert.Equal("next", await GetAsync("/proxy"));
        Assert.Equal(0, pages.Calls);
        var index = XDocument.Parse(await GetAsync("/sitemap.xml"));
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        XNamespace images = "http://www.google.com/schemas/sitemap-image/1.1";
        Assert.Equal(ns + "sitemapindex", index.Root.Name);
        var paths = new List<string>();
        foreach (var link in index.Descendants(ns + "loc"))
        {
            var xml = await GetAsync(new Uri(link.Value).AbsolutePath);
            var part = XDocument.Parse(xml);
            Assert.Equal(ns + "urlset", part.Root.Name);
            paths.AddRange(part.Descendants(ns + "loc").Select(e => e.Value));
            foreach (var url in part.Descendants(ns + "url"))
            {
                Assert.Equal("https://example.test/Cover.png?w=10&h=25", url.Descendants(images + "loc").Single().Value);
                Assert.Equal("2026-01-02T03:04:05.0000000Z", url.Element(ns + "lastmod").Value);
            }
        }
        Assert.Equal(Enumerable.Range(1, 4).Select(i => $"https://example.test/A&B-{i}"), paths);
        Assert.Equal(1, pages.Calls);
        app.Services.GetRequiredService<SitemapCache>().Invalidate();
        Assert.Equal(index.ToString(), XDocument.Parse(await GetAsync("/sitemap.xml")).ToString());
        Assert.Equal(2, pages.Calls);

        var options = app.Services.GetRequiredService<DiscoveryOptions>();
        options.ExcludePath = path => path == "/sitemap.xml";
        Assert.Equal("next", await GetAsync("/sitemap.xml"));
        Assert.Equal("next", await GetAsync("/sitemap-1.xml"));
        Assert.DoesNotContain("Sitemap:", await GetAsync("/robots.txt"));
        options.PublishSitemap = false;
        options.ExcludePath = _ => false;
        Assert.Equal("next", await GetAsync("/sitemap.xml"));

        var root = Directory.CreateTempSubdirectory("hypnotech-static-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "robots.txt"), "static", TestContext.Current.CancellationToken);
            using var provider = new PhysicalFileProvider(root.FullName);
            app.Environment.WebRootFileProvider = provider;
            Assert.Equal("next", await GetAsync("/robots.txt"));
        }
        finally
        {
            root.Delete(true);
        }
    }

    private sealed class Pages : ISitemapProvider
    {
        public int Calls { get; private set; }

        public async IAsyncEnumerable<SitemapPage> GetPagesAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Calls++;
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var path in new[] { "https://elsewhere.test/", "//example.test/", "/checkout/return",
                "/api/item", "/Admin", "/private", "/shop/p?option=a", "/shop#detail", "/proxy/content", "/../secret" })
            {
                yield return new(path);
            }
            yield return new("/hidden", Indexable: false);
            yield return new("/gone", StatusCode: 404);
            yield return new("/alias", StatusCode: 301);
            foreach (var number in new[] { 1, 1, 2, 3, 4 })
            {
                yield return new($"/A&B-{number}", ["/Cover.png?w=10&h=25", "/checkout/token"],
                    new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
            }
        }
    }
}
