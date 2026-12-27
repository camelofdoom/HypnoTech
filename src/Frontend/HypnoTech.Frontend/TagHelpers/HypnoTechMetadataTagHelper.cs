using System.Text.Json;
using HypnoTech.Frontend.Metadata;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace HypnoTech.Frontend.TagHelpers;

[HtmlTargetElement("hypnotech-metadata")]
public sealed class HypnoTechMetadataTagHelper(PageMetadataResolver resolver) : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;
        output.Content.Clear();
        var head = resolver.Resolve(ViewContext);

        TagBuilder Element(string tag)
        {
            var element = new TagBuilder(tag);
            element.Attributes["data-hypnotech-meta"] = "";
            if (tag is "meta" or "link")
            {
                element.TagRenderMode = TagRenderMode.SelfClosing;
            }
            output.Content.AppendHtml(element);
            return element;
        }

        void Meta(string attribute, string key, string value)
        {
            if (value == null)
            {
                return;
            }
            var element = Element("meta");
            element.Attributes[attribute] = key;
            element.Attributes["content"] = value;
        }

        Element("title").InnerHtml.Append(head.Title);
        Meta("name", "Description", head.Description);
        Meta("name", "robots", head.Robots);
        if (head.CanonicalUrl != null)
        {
            var canonical = Element("link");
            canonical.Attributes["rel"] = "canonical";
            canonical.Attributes["href"] = head.CanonicalUrl;
        }
        foreach (var (language, href) in head.Alternates)
        {
            var link = Element("link");
            link.Attributes["rel"] = "alternate";
            link.Attributes["hreflang"] = language;
            link.Attributes["href"] = href;
        }
        foreach (var (property, value) in head.OpenGraph)
        {
            Meta("property", property, value);
        }
        foreach (var (name, value) in head.Twitter)
        {
            Meta("name", name, value);
        }
        foreach (var item in head.JsonLd)
        {
            var script = Element("script");
            script.Attributes["type"] = "application/ld+json";
            // The default encoder escapes HTML delimiters, including closing script tags.
            script.InnerHtml.AppendHtml(JsonSerializer.Serialize(item));
        }
    }
}
