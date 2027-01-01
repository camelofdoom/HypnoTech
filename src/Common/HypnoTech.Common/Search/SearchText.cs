using System;
using System.Globalization;
using System.Net;
using System.Text;
using HtmlAgilityPack;

namespace HypnoTech.Common.Search;

public sealed record TitleRules(string SiteName, string Separator = " - ", int Target = 50, int Warning = 55)
{
    public string Format(string value, bool brand = true)
    {
        var site = SearchText.Clean(SiteName);
        var title = SearchText.Clean(value) ?? site ?? "";
        var suffix = Separator + site;
        return brand && site != null && !title.Equals(site, StringComparison.OrdinalIgnoreCase)
            && !title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && Count(title + suffix) <= Target
            ? title + suffix : title;
    }

    public static int Count(string title) => new StringInfo(title).LengthInTextElements;
}

public static class SearchText
{
    public static string Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string PlainText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var document = new HtmlDocument();
        document.LoadHtml(html);
        var text = new StringBuilder();
        Append(document.DocumentNode, text);
        return Clean(string.Join(' ', text.ToString().Split((char[])null, StringSplitOptions.RemoveEmptyEntries)));
    }

    private static void Append(HtmlNode node, StringBuilder text)
    {
        if (node is HtmlTextNode value)
        {
            text.Append(WebUtility.HtmlDecode(value.Text));
            return;
        }
        if (node.Name is "script" or "style" or "template" or "noscript" || node.Attributes.Contains("hidden"))
        {
            return;
        }

        // Inline markup can split a word. Block boundaries and line breaks separate words.
        var boundary = node.Name is "br" or "p" or "div" or "section" or "article" or "aside" or "header" or
            "footer" or "li" or "dt" or "dd" or "td" or "th" or "hr" or "blockquote" or "pre" or "figure" or
            "figcaption" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
        if (boundary)
        {
            text.Append(' ');
        }

        foreach (var child in node.ChildNodes)
        {
            Append(child, text);
        }

        if (boundary)
        {
            text.Append(' ');
        }
    }
}
