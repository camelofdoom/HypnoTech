using System;
using System.Net;
using System.Text;
using HtmlAgilityPack;

namespace HypnoTech.Common.Emails.MailingLists;

// Rebuild the supported markup instead of copying editor HTML into a subscriber's email.
internal sealed class MailingListContent(Uri origin)
{
    private readonly StringBuilder _html = new();
    private readonly StringBuilder _text = new();

    internal string Html => _html.ToString();
    internal string Text => _text.ToString().Trim();

    internal static MailingListContent Read(string message, Uri origin)
    {
        var document = new HtmlDocument { OptionMaxNestedChildNodes = 100 };
        document.LoadHtml(message);
        var content = new MailingListContent(origin);
        content.Append(document.DocumentNode);
        if (string.IsNullOrWhiteSpace(content.Text) && !content.Html.Contains("<img ", StringComparison.Ordinal))
        {
            throw new FormatException("Add some text or upload an image before sending.");
        }
        return content;
    }

    private void Append(HtmlNode node)
    {
        if (node is HtmlTextNode text)
        {
            var value = WebUtility.HtmlDecode(text.Text);
            _html.Append(WebUtility.HtmlEncode(value));
            _text.Append(value);
            return;
        }

        var tag = node.Name;
        if (tag is "script" or "style" or "iframe" or "object" or "template" or "svg" or "math")
        {
            return;
        }
        if (tag == "img")
        {
            var source = PublicUrl(node, "src");
            if (source == null || source.Authority != origin.Authority)
            {
                return;
            }
            var alt = WebUtility.HtmlDecode(node.GetAttributeValue("alt", ""));
            _html.Append($"<img src=\"{WebUtility.HtmlEncode(source.AbsoluteUri)}\" alt=\"{WebUtility.HtmlEncode(alt)}\" " +
                "width=\"560\" style=\"display:block;max-width:100%;height:auto;margin:16px auto;border:0\">");
            _text.AppendLine(alt);
            return;
        }
        if (tag is "br" or "hr")
        {
            _html.Append($"<{tag}>");
            _text.AppendLine();
            return;
        }

        var link = tag == "a" ? PublicUrl(node, "href") : null;
        var block = tag is "p" or "h2" or "h3" or "ul" or "ol" or "li" or "blockquote";
        var keep = block || tag is "strong" or "b" or "em" or "i" or "u";
        if (link != null)
        {
            _html.Append($"<a href=\"{WebUtility.HtmlEncode(link.AbsoluteUri)}\">");
        }
        else if (keep)
        {
            _html.Append($"<{tag}>");
            if (tag == "li")
            {
                _text.Append("- ");
            }
        }

        foreach (var child in node.ChildNodes)
        {
            Append(child);
        }

        if (link != null)
        {
            _html.Append("</a>");
            _text.Append($" ({link.AbsoluteUri})");
        }
        else if (keep)
        {
            _html.Append($"</{tag}>");
            if (block)
            {
                _text.AppendLine();
            }
        }
    }

    private Uri PublicUrl(HtmlNode node, string attribute)
    {
        var value = WebUtility.HtmlDecode(node.GetAttributeValue(attribute, "")).Trim();
        if (value.Length == 0 || !Uri.TryCreate(origin, value, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || url.UserInfo.Length > 0)
        {
            return null;
        }
        return url;
    }
}
