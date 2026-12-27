using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HypnoTech.Frontend.Metadata;

public sealed class PageMetadataResolver(
    PublicUrls urls, IOptions<PageMetadataOptions> options, ILogger<PageMetadataResolver> logger)
{
    public ResolvedPageMetadata Resolve(ViewContext context)
    {
        var data = context.ViewData;
        var page = data[nameof(PageMetadata)] as PageMetadata ?? new PageMetadata();
        var generated = data[PageMetadata.GeneratedKey] as PageMetadata ?? new PageMetadata();
        var settings = options.Value;
        var defaults = settings.Defaults;
        var title = FormatTitle(page.Title ?? generated.Title ?? data["Title"] as string ?? defaults.Title,
            page.IncludeSiteName ?? generated.IncludeSiteName ?? defaults.IncludeSiteName ?? true, settings);
        var http = context.HttpContext;
        if (http.Response.StatusCode >= 400 || data["Checkout"] is true ||
            string.Equals(context.RouteData.Values["controller"] as string, "Checkout", StringComparison.OrdinalIgnoreCase))
        {
            return new(title, null, null, "noindex", new Dictionary<string, string>(),
                new Dictionary<string, string>(), new Dictionary<string, string>(), []);
        }

        var description = PlainText(page.Description ?? generated.Description ??
            data["Description"] as string ?? defaults.Description);
        var route = generated.CanonicalUrl ?? data["CanonicalUrl"] as string ?? defaults.CanonicalUrl;
        var keys = page.QueryKeys ?? generated.QueryKeys ?? defaults.QueryKeys;
        var number = page.PageNumber ?? generated.PageNumber ?? defaults.PageNumber;
        var canonical = urls.Canonical(http.Request, page.CanonicalUrl ?? route, keys, number);
        if (canonical == null && !string.IsNullOrWhiteSpace(page.CanonicalUrl))
        {
            // Ignore unapproved overrides, but honour deliberate suppression with an empty string.
            canonical = urls.Canonical(http.Request, route, keys, number);
        }
        var image = page.Image ?? generated.Image ??
            (data["Image"] is string path ? new SocialImage(path) : defaults.Image);
        var imageUrl = urls.Absolute(image?.Url);
        var alternates = new Dictionary<string, string>();
        foreach (var (language, href) in page.Alternates ?? generated.Alternates ?? defaults.Alternates ?? new Dictionary<string, string>())
        {
            if (urls.Absolute(href) is string absolute)
            {
                alternates.Add(language, absolute);
            }
        }

        var graph = new Dictionary<string, string>();
        var twitter = new Dictionary<string, string>();
        if (Clean(page.OpenGraphType ?? generated.OpenGraphType ?? defaults.OpenGraphType ?? "website") is string type)
        {
            graph["og:type"] = type;
            Add(graph, "og:site_name", settings.SiteName);
            Add(graph, "og:title", title);
            Add(graph, "og:description", description);
            Add(graph, "og:url", canonical);
            if (imageUrl != null)
            {
                graph["og:image"] = imageUrl;
                Add(graph, "og:image:alt", image.Alt);
                Add(graph, "og:image:width", image.Width?.ToString(CultureInfo.InvariantCulture));
                Add(graph, "og:image:height", image.Height?.ToString(CultureInfo.InvariantCulture));
            }
        }
        if (Clean(page.Card ?? generated.Card ?? defaults.Card ?? (imageUrl == null ? "summary" : "summary_large_image")) is string card)
        {
            twitter["twitter:card"] = card;
            Add(twitter, "twitter:title", title);
            Add(twitter, "twitter:description", description);
            if (imageUrl != null)
            {
                twitter["twitter:image"] = imageUrl;
                Add(twitter, "twitter:image:alt", image.Alt);
            }
        }

        var jsonLd = (page.JsonLd ?? generated.JsonLd ?? defaults.JsonLd ?? [])
            .Select(item => JsonSerializer.SerializeToElement(item))
            .Where(item => item.ValueKind == JsonValueKind.Object).ToArray();
        return new(title, description, canonical, Clean(page.Robots ?? generated.Robots ?? defaults.Robots), alternates, graph, twitter, jsonLd);
    }

    private string FormatTitle(string value, bool brand, PageMetadataOptions settings)
    {
        var site = Clean(settings.SiteName);
        var title = Clean(value) ?? site ?? "";
        var suffix = settings.TitleSeparator + site;
        if (brand && site != null && !title.Equals(site, StringComparison.OrdinalIgnoreCase) &&
            !title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
            new StringInfo(title + suffix).LengthInTextElements <= settings.TitleTarget)
        {
            title += suffix;
        }

        var length = new StringInfo(title).LengthInTextElements;
        if (length > settings.TitleWarningThreshold)
        {
            logger.LogWarning("Page title length {Length} exceeds the editorial threshold {Threshold}.",
                length, settings.TitleWarningThreshold);
        }
        return title;
    }

    private static string PlainText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var document = new HtmlDocument();
        document.LoadHtml(value);
        var text = document.DocumentNode.Descendants().OfType<HtmlTextNode>()
            .Where(node => !node.Ancestors().Any(parent => parent.Name is "script" or "style"))
            .Select(node => WebUtility.HtmlDecode(node.Text));
        return Clean(string.Join(' ', string.Join(' ', text).Split((char[])null, StringSplitOptions.RemoveEmptyEntries)));
    }

    private static string Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Add(Dictionary<string, string> tags, string key, string value)
    {
        if (Clean(value) is string text)
        {
            tags[key] = text;
        }
    }
}
