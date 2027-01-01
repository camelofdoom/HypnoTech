using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using HtmlAgilityPack;
using HypnoTech.Cms.Startup;
using HypnoTech.Common.Dal.MongoDb;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Emails;
using HypnoTech.Common.Emails.MailingLists;
using HypnoTech.Common.Models.Settings;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Public_link_previews_and_unprotected_forms_cannot_remove_subscribers(bool useSiteView)
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = CreateHost(admin: false, useSiteView: useSiteView);
        app.MapMailingListUnsubscribe();
        await app.StartAsync(token);
        using var client = Client(app);
        await using var scope = app.Services.CreateAsyncScope();
        var list = scope.ServiceProvider.GetRequiredService<MailingListService>();
        await list.SubscribeFromPaidCheckoutAsync(null, true, DateTime.UtcNow, Consent, token);
        await list.SubscribeFromPaidCheckoutAsync("old@example.test", true, DateTime.UtcNow, "Old wording", token);
        Assert.Equal(0, await list.CountAsync(token));
        await list.SubscribeFromPaidCheckoutAsync("listener@example.test", true, DateTime.UtcNow, Consent, token);
        var subscriber = Assert.Single(await list.SearchAsync(null, 0, 10, token));

        using var invalid = await client.GetAsync($"{Unsubscribe}?token=short", token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var preview = await client.GetAsync($"{Unsubscribe}?token={subscriber.UnsubscribeToken}", token);
        preview.EnsureSuccessStatusCode();
        Assert.True(preview.Headers.CacheControl.NoStore);
        Assert.Equal("no-referrer", preview.Headers.GetValues("Referrer-Policy").Single());
        var html = await preview.Content.ReadAsStringAsync(token);
        Assert.Contains("noindex", preview.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal(useSiteView, html.Contains("Lantern House", StringComparison.Ordinal));
        Assert.DoesNotContain(subscriber.Email, html);
        Assert.Contains($"action=\"{Unsubscribe}\"", html);
        Assert.Equal(subscriber.UnsubscribeToken, Hidden(html, "token"));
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
            var confirmation = await result.Content.ReadAsStringAsync(token);
            Assert.Equal(useSiteView, confirmation.Contains("Lantern House", StringComparison.Ordinal));
            Assert.Contains("You have been unsubscribed.", confirmation);
            Assert.DoesNotContain(value, confirmation);
            Assert.DoesNotContain("<form", confirmation);
            Assert.Equal(0, await list.CountAsync(token));
        }
    }

    [Fact]
    public async Task Admin_requires_permission_and_protected_posts_for_search_export_and_removal()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = CreateHost(admin: true);
        MapAdmin(app);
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

    [Fact]
    public async Task Editor_can_test_review_and_send_individual_updates_only_to_current_subscribers()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = CreateHost(admin: true);
        MapAdmin(app);
        await app.StartAsync(token);
        using var client = Client(app);
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        await users.AddUserAsync(new AdminUser { Username = "Editor", Email = "editor@example.test" }, token);
        var list = scope.ServiceProvider.GetRequiredService<MailingListService>();
        var sender = (TestSender)scope.ServiceProvider.GetRequiredService<IMailingListSender>();
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            await list.SubscribeFromPaidCheckoutAsync($"{name}@example.test", true, DateTime.UtcNow, Consent, token);
        }

        await client.GetStringAsync("/test-login/logs", token);
        using var forbidden = await client.GetAsync(Admin + "/Compose", token);
        Assert.Equal(HttpStatusCode.Unauthorized, forbidden.StatusCode);
        await client.GetStringAsync("/test-login/mailinglists", token);
        var compose = await client.GetStringAsync(Admin + "/Compose", token);
        var csrf = Hidden(compose, "__RequestVerificationToken");
        const string message = """
            <h2>New release</h2><p><strong>Out now</strong> <em>on vinyl</em></p>
            <img src="/Images/MailingList/cover.jpg" alt="Album artwork" onerror="alert(1)">
            <ul><li><a href="/releases/one">Listen</a></li></ul>
            <script>alert(2)</script><img src="https://tracker.example.test/open.png">
            <a href="javascript:alert(3)">Unsafe</a>
            """;
        Task<HttpResponseMessage> PostAsync(string action, string button, string subject = "News") =>
            client.PostAsync(Admin + action, Form(("__RequestVerificationToken", csrf),
                ("subject", subject), ("message", message), ("to", "outsider@example.test"), (button, "true")), token);

        using var forged = await client.PostAsync(Admin + "/Send", Form(("confirm", "true")), token);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var invalid = await PostAsync("/Send", "confirm", "Bad\nSubject");
        using var edit = await PostAsync("/Send", "edit");
        using var empty = await client.PostAsync(Admin + "/Send", Form(("confirm", "true"),
            ("subject", "Blank"), ("message", "<p>&nbsp;</p>"), ("__RequestVerificationToken", csrf)), token);
        Assert.Contains("text or an uploaded image", await empty.Content.ReadAsStringAsync(token));
        Assert.Empty(sender.Messages);

        using var test = await PostAsync("/Review", "sendTest");
        Assert.Contains("Test sent to editor@example.test", await test.Content.ReadAsStringAsync(token));
        Assert.Equal("editor@example.test", Assert.Single(sender.Messages).To);
        Assert.DoesNotContain("?token=", sender.Messages[0].Body);
        var sample = sender.Messages[0].Html;
        Assert.Contains("<strong>Out now</strong>", sample);
        Assert.Contains("<em>on vinyl</em>", sample);
        Assert.Contains("https://example.test/Images/MailingList/cover.jpg", sample);
        Assert.Contains("alt=\"Album artwork\"", sample);
        Assert.Contains("href=\"https://example.test/releases/one\"", sample);
        Assert.DoesNotContain("alert(", sample);
        Assert.DoesNotContain("tracker.example.test", sample);
        Assert.DoesNotContain("?token=", sample);
        sender.Messages.Clear();

        using var review = await PostAsync("/Review", "preview");
        var preview = await review.Content.ReadAsStringAsync(token);
        Assert.Contains("4 subscribers", preview);
        var document = new HtmlDocument();
        document.LoadHtml(preview);
        var frame = document.DocumentNode.SelectSingleNode("//iframe");
        Assert.Equal(sample, WebUtility.HtmlDecode(frame.GetAttributeValue("srcdoc", "")));
        Assert.DoesNotContain("allow-scripts", frame.GetAttributeValue("sandbox", ""));
        Assert.Empty(sender.Messages);

        var withdrawn = Assert.Single(await list.SearchAsync("d@", 0, 10, token));
        await list.UnsubscribeAsync(withdrawn.UnsubscribeToken, token);
        using var send = await PostAsync("/Send", "confirm");
        Assert.Equal(HttpStatusCode.Redirect, send.StatusCode);
        Assert.Contains("Sent 2. Skipped 0. Failed 1.", await client.GetStringAsync(Admin, token));
        Assert.Equal(["a@example.test", "c@example.test"], sender.Messages.Select(item => item.To));
        foreach (var item in sender.Messages)
        {
            var recipient = Assert.Single(await list.SearchAsync(item.To, 0, 10, token));
            Assert.Contains("Out now", item.Body);
            Assert.Contains("https://example.test/releases/one", item.Body);
            Assert.Contains("Album artwork", item.Body);
            Assert.DoesNotContain("<strong>", item.Body);
            Assert.Contains("<strong>Out now</strong>", item.Html);
            Assert.Contains("unsubscribe?token=" + recipient.UnsubscribeToken, item.Html);
            Assert.EndsWith("?token=" + recipient.UnsubscribeToken, item.Body);
        }
    }

    [Fact]
    public async Task Default_email_layout_uses_the_hosts_existing_brand_partials()
    {
        var token = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory("lantern-updates-");
        try
        {
            var partials = root.CreateSubdirectory("EmailTemplates/Partials");
            await File.WriteAllTextAsync(Path.Combine(partials.FullName, "Header.hbs"),
                "<header><img src=\"{{LogoImage}}\" alt=\"Lantern logo\"></header>", token);
            await File.WriteAllTextAsync(Path.Combine(partials.FullName, "Footer.hbs"), "<footer>Lantern House</footer>", token);
            await using var app = CreateHost(admin: false, root.FullName);
            await using var scope = app.Services.CreateAsyncScope();
            var list = scope.ServiceProvider.GetRequiredService<MailingListService>();
            var preview = await list.PreviewAsync("Album <news>", "<p>Release &amp; tour</p>", token);
            Assert.Contains("https://example.test/img/emails/logo.png", preview);
            Assert.Contains("<footer>Lantern House</footer>", preview);
            Assert.Contains("Album &lt;news&gt;", preview);
            Assert.Contains("<p>Release &amp; tour</p>", preview);
        }
        finally
        {
            root.Delete(true);
        }
    }

    private sealed class TestSender : IMailingListSender
    {
        public List<(string To, string Body, string Html)> Messages { get; } = [];

        public Task SendAsync(string to, string subject, string plainText, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task SendHtmlAsync(string to, string subject, string html, string plainText,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (to == "b@example.test")
            {
                throw new System.Net.Mail.SmtpException("Synthetic failure");
            }
            Messages.Add((to, plainText, html));
            return Task.CompletedTask;
        }
    }

    private static void MapAdmin(WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/test-login/{role}", async (Microsoft.AspNetCore.Http.HttpContext context, string role) =>
        {
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "Editor"), new Claim(ClaimTypes.Role, role)],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(new ClaimsPrincipal(identity));
        });
        app.MapControllerRoute("areas", "{area:exists}/{controller=Home}/{action=Index}/{id?}");
    }

    private WebApplication CreateHost(bool admin, string root = null, bool useSiteView = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = useSiteView ? typeof(Website.Startup).Assembly.GetName().Name : null,
            ContentRootPath = root
        });
        builder.Logging.ClearProviders();
        builder.Configuration["AllowedHosts"] = "127.0.0.1";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Mongo:Server"] = mongo.Host;
        builder.Configuration["Mongo:Port"] = mongo.Port.ToString();
        builder.Configuration["Mongo:Database"] = $"mailing_{Guid.NewGuid():N}";
        builder.Services.UseMongoDbForCommon(builder.Configuration);
        builder.Services.AddSingleton<IMailingListSender, TestSender>();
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
