using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using HtmlAgilityPack;
using HypnoTech.Common.Search;
using HypnoTech.Frontend.Metadata;
using HypnoTech.Frontend.Startup;
using HypnoTech.Frontend.TagHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class PageMetadataTests
{
    private static ServiceProvider Services(string origin = "https://public.test") =>
        new ServiceCollection().AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { ["CanonicalUrl"] = origin }).Build())
            .AddPageMetadata(options =>
            {
                options.SiteName = "House";
                options.AdditionalCanonicalOrigins = ["https://other.test"];
                options.Defaults = new PageMetadata { Title = "Default", Description = "Default copy", Robots = "index" };
            }).BuildServiceProvider();

    private static ViewContext View()
    {
        var view = new ViewContext
        {
            HttpContext = new DefaultHttpContext(),
            RouteData = new RouteData(),
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
        };
        view.HttpContext.Request.Host = new HostString("request.invalid");
        view.HttpContext.Request.PathBase = "/Base";
        view.HttpContext.Request.Path = "/Art/My Print";
        view.HttpContext.Request.QueryString = new QueryString("?utm_source=x&option=AbC&gclid=1&page=9&lang=En%2BFr");
        return view;
    }

    [Fact]
    public void Search_text_preserves_inline_words_and_decodes_rich_text_once()
    {
        Assert.Equal("Music &amp; light. Doors open", SearchText.PlainText(
            "<p>Mu<em>sic</em> &amp;amp; light.</p><div>Doors<br>open</div><span hidden>hidden</span><script>ignored</script>"));
        Assert.Null(SearchText.PlainText("<style>ignored</style>"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("file:///tmp")]
    [InlineData("https://user:pass@example.test")]
    [InlineData("https://example.test/foo")]
    [InlineData("https://example.test/?x=1")]
    [InlineData("https://example.test/#ref")]
    public void Rejects_invalid_origins(string value)
    {
        using var services = Services(value);
        Assert.Throws<InvalidOperationException>(() => services.GetRequiredService<PublicUrls>());
    }

    [Fact]
    public void Public_urls_use_approved_origins_and_only_validated_parameters()
    {
        using var services = Services();
        var urls = services.GetRequiredService<PublicUrls>();
        var request = View().HttpContext.Request;
        Assert.Equal("https://public.test/Base/Art/My%20Print", urls.Canonical(request, null, [], 1));
        Assert.Equal("https://other.test/A%20B?lang=En%2BFr&page=2",
            urls.Canonical(request, "https://other.test/A%20B?gclid=123#ref", ["lang", "page"], 2));
        Assert.Equal("https://public.test/P?lang=de-DE", urls.Canonical(request, "/P?lang=de-DE", ["lang"], null));
        Assert.Equal("https://public.test/P?option=AbC", urls.Absolute("/P?option=AbC#ref"));
        Assert.Null(urls.Canonical(request, "https://request.invalid/ok", [], null));
        Assert.Null(urls.Absolute("//other.test/"));
        Assert.Null(urls.Absolute("javascript:alert(1)"));
    }

    [Fact]
    public void Explicit_values_can_override_or_suppress_generated_values_and_defaults()
    {
        using var services = Services();
        var resolver = services.GetRequiredService<PageMetadataResolver>();
        var view = View();
        Assert.Equal("Default copy", resolver.Resolve(view).Description);
        view.ViewData["Description"] = "<p>A &amp; B</p><script>ignore()</script><p>Next</p>";
        view.ViewData["Title"] = "Show - House";
        view.ViewData["CanonicalUrl"] = "/Show";
        var generated = resolver.Resolve(view);
        Assert.Equal("Show - House", generated.Title);
        Assert.Equal("A & B Next", generated.Description);
        Assert.Equal("https://public.test/Show", generated.CanonicalUrl);
        view.ViewData[PageMetadata.GeneratedKey] = new PageMetadata
        {
            CanonicalUrl = "/Generated",
            Title = "Generated",
            Robots = "noarchive"
        };
        view.ViewData[nameof(PageMetadata)] = new PageMetadata { CanonicalUrl = "https://unapproved.test/" };
        var fallback = resolver.Resolve(view);
        Assert.Equal("Generated - House", fallback.Title);
        Assert.Equal("https://public.test/Generated", fallback.CanonicalUrl);
        Assert.Equal("noarchive", fallback.Robots);
        view.ViewData[nameof(PageMetadata)] = new PageMetadata
        {
            Title = "Override",
            IncludeSiteName = false,
            Description = "",
            Robots = "",
            CanonicalUrl = "",
            OpenGraphType = "",
            Card = ""
        };
        var head = resolver.Resolve(view);
        Assert.Equal("Override", head.Title);
        Assert.Null(head.Description);
        Assert.Null(head.CanonicalUrl);
        Assert.Null(head.Robots);
        Assert.Empty(head.OpenGraph);
        Assert.Empty(head.Twitter);
    }

    [Fact]
    public void Title_target_counts_graphemes_including_suffix_and_never_truncates()
    {
        using var services = Services();
        var resolver = services.GetRequiredService<PageMetadataResolver>();
        var view = View();
        var title = new string('a', 41) + "🌙";
        view.ViewData["Title"] = title;
        Assert.Equal(title + " - House", resolver.Resolve(view).Title);
        view.ViewData["Title"] = title + "!";
        Assert.Equal(title + "!", resolver.Resolve(view).Title);
        view.ViewData["Title"] = title + title;
        Assert.Equal(title + title, resolver.Resolve(view).Title);
    }

    [Fact]
    public void Razor_encodes_text_and_multiple_json_objects_without_changing_schema_keys()
    {
        using var services = Services();
        var view = View();
        const string hostile = "𝄞 </script><script>alert(1)</script> & \"";
        view.ViewData[nameof(PageMetadata)] = new PageMetadata
        {
            Title = hostile,
            Image = new SocialImage("/Cover Art.png", hostile, 1200, 630),
            Alternates = new Dictionary<string, string> { ["fr"] = "/Fr" },
            JsonLd = [new Dictionary<string, string> { ["@context"] = "https://schema.org", ["@id"] = hostile },
                new { CaseSensitive = "Été" }]
        };
        var helper = new HypnoTechMetadataTagHelper(services.GetRequiredService<PageMetadataResolver>()) { ViewContext = view };
        var output = new TagHelperOutput("hypnotech-metadata", new TagHelperAttributeList(),
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        helper.Process(null, output);
        var html = output.Content.GetContent();
        Assert.DoesNotContain("<script>alert", html);
        var document = new HtmlDocument();
        document.LoadHtml(html);
        var scripts = document.DocumentNode.SelectNodes("//script");
        Assert.Equal(2, scripts.Count);
        using var first = JsonDocument.Parse(scripts[0].InnerText);
        using var second = JsonDocument.Parse(scripts[1].InnerText);
        Assert.Equal(hostile, first.RootElement.GetProperty("@id").GetString());
        Assert.Equal("https://schema.org", first.RootElement.GetProperty("@context").GetString());
        Assert.Equal("Été", second.RootElement.GetProperty("CaseSensitive").GetString());
        Assert.Contains("https://public.test/Cover%20Art.png", html);
        Assert.Contains("og:image:width", html);
        Assert.Contains("twitter:image:alt", html);
        Assert.Contains("https://public.test/Fr", html);
    }
}
