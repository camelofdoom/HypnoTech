using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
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

    private static async Task<IResult> UnsubscribeAsync(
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
                return Results.BadRequest();
            }

            var csrf = antiforgery.GetAndStoreTokens(context);
            return Page($"""
                <form method="post" action="{Path}">
                    <input type="hidden" name="{WebUtility.HtmlEncode(csrf.FormFieldName)}" value="{WebUtility.HtmlEncode(csrf.RequestToken)}">
                    <input type="hidden" name="token" value="{WebUtility.HtmlEncode(token)}">
                    <button type="submit">Unsubscribe</button>
                </form>
                """);
        }

        if (!request.HasFormContentType || !await antiforgery.IsRequestValidAsync(context))
        {
            return Results.BadRequest();
        }
        var form = await request.ReadFormAsync(context.RequestAborted);
        await service.UnsubscribeAsync(form["token"].ToString(), context.RequestAborted);
        return Page("You have been unsubscribed.");
    }

    private static IResult Page(string content) => Results.Content($"""
        <!doctype html>
        <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>Mailing list</title></head><body><main><h1>Mailing list</h1>{content}</main></body></html>
        """, "text/html; charset=utf-8");
}
