using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace HypnoTech.Ecommerce.Frontend.TagHelpers
{
    [HtmlTargetElement("hypnotech-checkout-event", TagStructure = TagStructure.WithoutEndTag)]
    public sealed class HypnoTechCheckoutEventTagHelper(IOrderRepository orders) : TagHelper
    {
        [ViewContext]
        [HtmlAttributeNotBound]
        public ViewContext ViewContext { get; set; }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            var http = ViewContext.HttpContext;
            if (!http.Items.Remove(typeof(CheckoutOutcome), out var value) || value is not CheckoutOutcome outcome ||
                (outcome.PendingCancellationId is string id && !await ConfirmCancellationAsync(id)))
            {
                output.SuppressOutput();
                return;
            }

            var name = outcome.IsPaid ? "checkout:completed" : "checkout:cancelled";
            output.TagName = "script";
            output.TagMode = TagMode.StartTagAndEndTag;
            output.Content.SetHtmlContent($"$(function () {{ events.notify?.(\"{name}\"); }});");
        }

        private async Task<bool> ConfirmCancellationAsync(string id)
        {
            // A query string or a PayPal cookie alone cannot establish a cancellation.
            try
            {
                if (ViewContext.TempData.Peek("PaymentId") as string != id)
                {
                    return false;
                }

                var order = await orders.GetOrderAsync(id, ViewContext.HttpContext.RequestAborted);
                if (order?.Status != "CANCELLED")
                {
                    return false;
                }

                ViewContext.TempData.Remove("PaymentId");
                return true;
            }
            catch (Exception)
            {
                // An optional lookup must never prevent the cancellation page from rendering.
                return false;
            }
        }
    }
}
