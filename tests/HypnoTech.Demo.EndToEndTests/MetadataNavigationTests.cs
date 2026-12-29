using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class MetadataNavigationTests(DemoEndToEndFixture fixture) : DemoPageTest(fixture)
{
    private const string Product = "/shop/lantern-house-risograph";
    private const string Indigo = "64b710000000000000000002";

    private static Task NavigateAsync(IPage page, string path) =>
        page.EvaluateAsync("""
            path => {
                history.pushState({}, '', path);
                window.dispatchEvent(new PopStateEvent('popstate'));
            }
            """, path);

    private static Task<string> HeadAsync(IPage page) =>
        page.Locator("head [data-hypnotech-meta]").EvaluateAllAsync<string>("""
            nodes => JSON.stringify(nodes.map(n => [
                n.tagName, Array.from(n.attributes, a => [a.name, a.value]).sort(),
                n.tagName === 'SCRIPT' ? JSON.parse(n.textContent) : n.textContent
            ]))
            """);

    [Fact]
    public async Task Direct_without_javascript_matches_navigation_including_errors_and_history()
    {
        await using var direct = await Fixture.Browser.NewContextAsync(new() { JavaScriptEnabled = false, IgnoreHTTPSErrors = true });
        var original = await direct.NewPageAsync();
        var variant = Product + "?option=" + Indigo + "&utm_source=demo";
        await original.GotoAsync(Fixture.WebsiteUrl + variant);
        await Assertions.Expect(original.GetByLabel("Choose an option")).ToHaveValueAsync(Indigo);
        await Assertions.Expect(original.Locator("[data-option-price='" + Indigo + "']")).ToBeVisibleAsync();
        await Assertions.Expect(original.Locator("link[rel=canonical]")).ToHaveAttributeAsync("href", Fixture.WebsiteUrl + Product);
        var product = await HeadAsync(original);
        Assert.Contains("ProductGroup", product);
        await original.GotoAsync(Fixture.WebsiteUrl + "/Shop");
        var listing = await HeadAsync(original);
        var missing = await original.GotoAsync(Fixture.WebsiteUrl + "/shop/missing");
        Assert.Equal(404, missing.Status);
        var error = await HeadAsync(original);

        // Intentional 404s emit a browser network diagnostic. Still fail on any JavaScript error.
        await using var context = await Fixture.Browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        var errors = new List<string>();
        page.PageError += (_, message) => errors.Add(message);
        await page.GotoAsync(Fixture.WebsiteUrl + "/Shop");
        await page.EvaluateAsync("""
            () => {
                window.basket = document.querySelector('[data-testid=persistent-basket]');
                document.querySelectorAll('[data-hypnotech-meta]').forEach(n => n.remove());
                document.querySelector('link[rel=icon]').id = 'keep-me';
            }
            """);
        await NavigateAsync(page, variant);
        await Assertions.Expect(page.GetByTestId("product-detail")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel("Choose an option")).ToHaveValueAsync(Indigo);
        Assert.EndsWith(variant, page.Url);
        Assert.Equal(product, await HeadAsync(page));
        await Assertions.Expect(page.Locator("title")).ToHaveCountAsync(1);

        await NavigateAsync(page, "/Shop");
        await Assertions.Expect(page.GetByTestId("shop-list")).ToBeVisibleAsync();
        Assert.Equal(listing, await HeadAsync(page));
        await NavigateAsync(page, "/shop/missing");
        await Assertions.Expect(page.GetByTestId("not-found-page")).ToBeVisibleAsync();
        Assert.Equal(error, await HeadAsync(page));
        await page.GoBackAsync();
        await Assertions.Expect(page.GetByTestId("shop-list")).ToBeVisibleAsync();
        Assert.Equal(listing, await HeadAsync(page));
        await page.GoForwardAsync();
        await Assertions.Expect(page.GetByTestId("not-found-page")).ToBeVisibleAsync();
        Assert.Equal(error, await HeadAsync(page));
        await Assertions.Expect(page.Locator("head #keep-me")).ToHaveCountAsync(1);
        Assert.True(await page.EvaluateAsync<bool>("window.basket === document.querySelector('[data-testid=persistent-basket]')"));
        Assert.Empty(errors);
    }

    [Fact]
    public Task Late_success_and_failure_cannot_overwrite_a_newer_legacy_response() =>
        RunJourneyAsync(nameof(Late_success_and_failure_cannot_overwrite_a_newer_legacy_response), async page =>
        {
            await page.GotoAsync(Fixture.WebsiteUrl + Product);
            await page.WaitForFunctionAsync("() => window.demoEvents?.includes('product:viewed')");
            // Control completion order without sleeps, including the obsolete network failure.
            await page.EvaluateAsync("""
                () => {
                    window.loaded = 0;
                    window.executed = 0;
                    events.on('page-loaded', () => loaded++);
                    window.testScript = {execute() { executed++; }};
                    window.pending = [];
                    window.XMLHttpRequest = class {
                        open(method, url) { this.responseURL = url; }
                        setRequestHeader() {}
                        send() { pending.push(this); }
                        finish(title) {
                            this.status = 200;
                            this.responseText = JSON.stringify({
                                title, html: '<pre>' + title + '\n\tLine 2</pre>', script: 'testScript',
                                canonicalUrl: this.responseURL, description: title
                            });
                            this.onload();
                        }
                    };
                }
                """);
            await NavigateAsync(page, "/older");
            await NavigateAsync(page, "/failed");
            await NavigateAsync(page, "/new");
            await page.EvaluateAsync("() => { pending[2].finish('New'); pending[0].finish('Old'); pending[1].onerror(); }");
            await Assertions.Expect(page).ToHaveTitleAsync("New - Lantern House");
            await Assertions.Expect(page.Locator("head script[type='application/ld+json']")).ToHaveCountAsync(0);
            Assert.Equal("New\n\tLine 2", await page.Locator("#content pre").TextContentAsync());
            Assert.Equal(1, await page.EvaluateAsync<int>("loaded"));
            Assert.Equal(["page:viewed", "product:viewed", "page:viewed"], await page.EvaluateAsync<string[]>("demoEvents"));
            Assert.Equal(1, await page.EvaluateAsync<int>("executed"));
            Assert.EndsWith("/new", page.Url);
        });

    [Fact]
    public Task Legacy_layout_recreates_missing_tags_without_duplicating_the_brand() =>
        RunJourneyAsync(nameof(Legacy_layout_recreates_missing_tags_without_duplicating_the_brand), async page =>
        {
            await page.RouteAsync("**/Shop", async route =>
            {
                var response = await route.FetchAsync();
                var html = System.Text.RegularExpressions.Regex.Replace(
                    await response.TextAsync(), "<title.*?</title>.*?<link rel=\"icon\"",
                    "<title>Legacy</title><link rel=\"icon\"", System.Text.RegularExpressions.RegexOptions.Singleline);
                await route.FulfillAsync(new() { Response = response, Body = html });
            });
            await page.GotoAsync(Fixture.WebsiteUrl + "/Shop");
            Assert.Equal("Legacy", await page.TitleAsync());
            await NavigateAsync(page, "/Articles");
            await Assertions.Expect(page.GetByTestId("articles-list")).ToBeVisibleAsync();
            await Assertions.Expect(page).ToHaveTitleAsync("Stories - Lantern House");
            await Assertions.Expect(page.Locator("link[rel=canonical]")).ToHaveAttributeAsync("href", Fixture.WebsiteUrl + "/articles");
            await Assertions.Expect(page.Locator("meta[name=Description]")).ToHaveCountAsync(1);
        });

    [Fact]
    public Task Redirect_replaces_history_and_an_unusable_response_loads_a_full_document() =>
        RunJourneyAsync(nameof(Redirect_replaces_history_and_an_unusable_response_loads_a_full_document), async page =>
        {
            const string oldProduct = "/shop/old-product";
            await Fixture.SeedProductRedirectAsync(oldProduct, Product, TestContext.Current.CancellationToken);
            await page.GotoAsync(Fixture.WebsiteUrl + "/Shop");
            await page.WaitForFunctionAsync("() => window.demoEvents?.length");
            await NavigateAsync(page, oldProduct);
            await Assertions.Expect(page.GetByTestId("product-detail")).ToBeVisibleAsync();
            Assert.EndsWith(Product, page.Url);
            Assert.Equal(["page:viewed", "page:viewed", "product:viewed"], await page.EvaluateAsync<string[]>("demoEvents"));
            await page.GoBackAsync();
            await Assertions.Expect(page.GetByTestId("shop-list")).ToBeVisibleAsync();
            await page.GoForwardAsync();
            await Assertions.Expect(page.GetByTestId("product-detail")).ToBeVisibleAsync();
            Assert.EndsWith(Product, page.Url);
            await page.RouteAsync("**/Articles", route => route.Request.ResourceType == "xhr"
                ? route.FulfillAsync(new() { ContentType = "application/json", Body = "{}" })
                : route.ContinueAsync());
            await NavigateAsync(page, "/Articles");
            await Assertions.Expect(page.GetByTestId("articles-list")).ToBeVisibleAsync();
            await Assertions.Expect(page).ToHaveTitleAsync("Stories - Lantern House");
        });
}
