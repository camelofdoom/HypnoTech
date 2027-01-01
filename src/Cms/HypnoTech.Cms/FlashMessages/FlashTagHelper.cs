using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace HypnoTech.Cms.FlashMessages
{
    [HtmlTargetElement("flash")]
    public sealed class FlashTagHelper : TagHelper
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ITempDataDictionaryFactory _tempDataFactory;

        public FlashTagHelper(
            IHttpContextAccessor httpContextAccessor,
            ITempDataDictionaryFactory tempDataFactory)
        {
            _httpContextAccessor = httpContextAccessor;
            _tempDataFactory = tempDataFactory;
        }

        public bool Dismissable { get; set; } = true;

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = null;

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null)
            {
                return;
            }

            var tempData = _tempDataFactory.GetTempData(httpContext);
            if (!tempData.TryGetValue(FlashMessage.TempDataKey, out var storedMessages))
            {
                return;
            }

            var messages = JsonSerializer.Deserialize<List<FlashMessageModel>>(
                storedMessages?.ToString() ?? string.Empty);
            if (messages == null)
            {
                return;
            }

            var html = new System.Text.StringBuilder();
            foreach (var message in messages)
            {
                var dismissableClass = Dismissable ? " alert-dismissible fade show" : string.Empty;
                html.Append("<div class=\"alert alert-")
                    .Append(HtmlEncoder.Default.Encode(message.Type))
                    .Append(dismissableClass)
                    .Append("\" role=\"alert\">");

                if (!string.IsNullOrWhiteSpace(message.Title))
                {
                    html.Append("<strong>")
                        .Append(HtmlEncoder.Default.Encode(message.Title))
                        .Append("</strong> ");
                }

                html.Append(HtmlEncoder.Default.Encode(message.Message));

                if (Dismissable)
                {
                    html.Append("<button type=\"button\" class=\"close\" data-dismiss=\"alert\" aria-label=\"Close\">")
                        .Append("<span aria-hidden=\"true\">&times;</span></button>");
                }

                html.Append("</div>");
            }

            output.Content.SetHtmlContent(html.ToString());
        }
    }
}
