using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Threading.Tasks;
using HtmlAgilityPack;
using HypnoTech.Cms.Startup;
using HypnoTech.Common.Dal.MongoDb;
using HypnoTech.Common.Emails;
using HypnoTech.Common.Emails.MailingLists;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class MailingListTests(DemoMongoFixture mongo) : IClassFixture<DemoMongoFixture>
{
    private const string Admin = "/Settings/MailingLists";
    private const string Unsubscribe = "/mailing-list/unsubscribe";
    private const string Consent = "Email me Lantern House news.";

    [Fact]
    public async Task Public_link_previews_and_unprotected_forms_cannot_remove_subscribers()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = CreateHost(admin: false);
        app.MapMailingListUnsubscribe();
        await app.StartAsync(token);
        using var client = Client(app);
        await using var scope = app.Services.CreateAsyncScope();
        var list = scope.ServiceProvider.GetRequiredService<MailingListService>();
        await list.SubscribeFromPaidCheckoutAsync("listener@example.test", true, DateTime.UtcNow, Consent, token);
        var subscriber = Assert.Single(await list.SearchAsync(null, 0, 10, token));

        using var preview = await client.GetAsync($"{Unsubscribe}?token={subscriber.UnsubscribeToken}", token);
        preview.EnsureSuccessStatusCode();
        Assert.True(preview.Headers.CacheControl.NoStore);
        Assert.Equal("no-referrer", preview.Headers.GetValues("Referrer-Policy").Single());
        var html = await preview.Content.ReadAsStringAsync(token);
        Assert.DoesNotContain(subscriber.Email, html);
        using var forged = await client.PostAsync(Unsubscribe, Form(("token", subscriber.UnsubscribeToken)), token);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(1, await list.CountAsync(token));

        var csrf = Hidden(html, "__RequestVerificationToken");
        var value = Hidden(html, "token");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var result = await client.PostAsync(Unsubscribe,
                Form(("token", value), ("__RequestVerificationToken", csrf)), token);
            result.EnsureSuccessStatusCode();
            Assert.Equal(0, await list.CountAsync(token));
        }
    }

    [Fact]
    public async Task Admin_requires_permission_and_protected_posts_for_search_export_and_removal()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = CreateHost(admin: true);
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/test-login/{role}", async (Microsoft.AspNetCore.Http.HttpContext context, string role) =>
        {
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "Editor"), new Claim(ClaimTypes.Role, role)],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(new ClaimsPrincipal(identity));
        });
        app.MapControllerRoute("areas", "{area:exists}/{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync(token);
        using var client = Client(app);
        await using var scope = app.Services.CreateAsyncScope();
        var list = scope.ServiceProvider.GetRequiredService<MailingListService>();
        await list.SubscribeFromPaidCheckoutAsync("=formula@example.test", true, DateTime.UtcNow, Consent, token);
        await list.SubscribeFromPaidCheckoutAsync("reader@example.test", true, DateTime.UtcNow, Consent, token);
        using var anonymous = await client.GetAsync(Admin, token);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        await client.GetStringAsync("/test-login/logs", token);
        using var forbidden = await client.GetAsync(Admin, token);
        Assert.Equal(HttpStatusCode.Unauthorized, forbidden.StatusCode);
        await client.GetStringAsync("/test-login/mailinglists", token);
        using var index = await client.GetAsync(Admin, token);
        var html = await index.Content.ReadAsStringAsync(token);
        Assert.True(index.IsSuccessStatusCode, html);
        Assert.Contains("2 subscribers", html);
        Assert.Contains(Consent, html);
        var csrf = Hidden(html, "__RequestVerificationToken");
        using var forged = await client.PostAsync(Admin + "/Export", Form(), token);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);

        using var csv = await client.PostAsync(Admin + "/Export", Form(("__RequestVerificationToken", csrf)), token);
        csv.EnsureSuccessStatusCode();
        Assert.True(csv.Headers.CacheControl.NoStore);
        Assert.Equal("email\r\n\"'=formula@example.test\"\r\n\"reader@example.test\"\r\n",
            await csv.Content.ReadAsStringAsync(token));

        using var filtered = await client.PostAsync(Admin + "/Search",
            Form(("__RequestVerificationToken", csrf), ("search", "reader")), token);
        var results = await filtered.Content.ReadAsStringAsync(token);
        Assert.Contains("reader@example.test", results);
        Assert.DoesNotContain("=formula@example.test", results);
        using var remove = await client.PostAsync(Admin + "/Unsubscribe",
            Form(("__RequestVerificationToken", csrf), ("token", Hidden(results, "token"))), token);
        Assert.Equal(HttpStatusCode.Redirect, remove.StatusCode);
        Assert.Equal(1, await list.CountAsync(token));
        Assert.Empty(await list.SearchAsync("reader", 0, 10, token));
    }

    private WebApplication CreateHost(bool admin)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration["AllowedHosts"] = "127.0.0.1";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Mongo:Server"] = mongo.Host;
        builder.Configuration["Mongo:Port"] = mongo.Port.ToString();
        builder.Configuration["Mongo:Database"] = $"mailing_{Guid.NewGuid():N}";
        builder.Services.UseMongoDbForCommon(builder.Configuration);
        builder.Services.AddMailingList("lantern", "news", new Uri("https://example.test"), Consent);
        if (admin)
        {
            builder.Services.AddCms(builder.Configuration, _ => { })
                .AddApplicationPart(typeof(HypnoTech.Cms.CmsOptions).Assembly)
                .AddMailingListManagement();
        }
        return builder.Build();
    }

    private static HttpClient Client(WebApplication app) =>
        new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(app.Urls.Single()) };

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));

    private static string Hidden(string html, string name)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return document.DocumentNode.SelectSingleNode($"//input[@name='{name}']").GetAttributeValue("value", "");
    }
}
