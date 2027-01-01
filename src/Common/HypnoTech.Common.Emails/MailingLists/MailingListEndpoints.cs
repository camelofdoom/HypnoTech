using System.Threading.Tasks;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;

namespace HypnoTech.Common.Emails.MailingLists;

public static class MailingListEndpoints
{
    internal const string Path = "/mailing-list/unsubscribe";

    public static IEndpointRouteBuilder MapMailingListUnsubscribe(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods(Path, ["GET", "POST"], UnsubscribeAsync).AllowAnonymous();
        return endpoints;
    }

    private static async Task UnsubscribeAsync(
        HttpContext context, IAntiforgery antiforgery, MailingListService service)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        var request = context.Request;
        if (HttpMethods.IsGet(request.Method))
        {
            var token = request.Query["token"].ToString();
            if (token.Length != 64)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            await RenderAsync(context, new UnsubscribeViewModel(token));
            return;
        }

        if (!request.HasFormContentType || !await antiforgery.IsRequestValidAsync(context))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        var form = await request.ReadFormAsync(context.RequestAborted);
        await service.UnsubscribeAsync(form["token"].ToString(), context.RequestAborted);
        await RenderAsync(context, new UnsubscribeViewModel(null));
    }

    private static Task RenderAsync(HttpContext context, UnsubscribeViewModel model)
    {
        // Keep the route opt-in even when a host maps conventional MVC routes.
        var action = new ActionContext(context, context.GetRouteData(), new ActionDescriptor());
        var view = new ViewResult
        {
            ViewName = "/Views/MailingList/Unsubscribe.cshtml",
            ViewData = new ViewDataDictionary<UnsubscribeViewModel>(new EmptyModelMetadataProvider(), action.ModelState)
            {
                Model = model
            }
        };
        return view.ExecuteResultAsync(action);
    }
}
