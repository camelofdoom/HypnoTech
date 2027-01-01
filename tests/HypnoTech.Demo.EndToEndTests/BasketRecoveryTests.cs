using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class BasketRecoveryTests(DemoEndToEndFixture fixture)
{
    private const string Product = "/shop/lantern-house-risograph";

    // These journeys deliberately generate HTTP errors. Check script errors separately.
    private static Task FailAsync(IRoute route) => route.FulfillAsync(new() { Status = 503 });

    [Fact]
    public async Task Basket_failure_stays_on_product_and_retry_restores_the_saved_item()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        var requests = 0;
        await page.RouteAsync("**/Basket/GetDetails*", route =>
        {
            Interlocked.Increment(ref requests);
            return FailAsync(route);
        });
        // Bound any regression to a single error navigation.
        await page.RouteAsync("**/Error/*", route => route.AbortAsync());
        await page.RouteAsync("**/Home/Error", route => route.AbortAsync());
        await page.GotoAsync(fixture.WebsiteUrl + Product);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();

        var basket = page.GetByTestId("persistent-basket");
        var retry = basket.GetByRole(AriaRole.Button, new() { Name = "Retry" });
        await Assertions.Expect(retry).ToBeVisibleAsync();
        await Assertions.Expect(basket.GetByText("Your basket is empty.")).ToBeHiddenAsync();
        await Assertions.Expect(basket.GetByRole(AriaRole.Link)).ToBeHiddenAsync();
        Assert.Equal(1, requests);
        await page.RunAndWaitForResponseAsync(() => retry.ClickAsync(), response => response.Status == 503);
        await Assertions.Expect(retry).ToBeVisibleAsync();
        Assert.Equal(2, requests);
        Assert.Equal(fixture.WebsiteUrl + Product, page.Url);

        await page.UnrouteAsync("**/Basket/GetDetails*");
        await retry.ClickAsync();
        await Assertions.Expect(basket).ToContainTextAsync("£14.00");
        await Assertions.Expect(retry).ToBeHiddenAsync();
        await Assertions.Expect(basket.GetByRole(AriaRole.Link)).ToBeVisibleAsync();
        Assert.Equal(1, await page.EvaluateAsync<int>("readCartFromCookie().length"));
        Assert.Empty(await page.PageErrorsAsync());
    }

    [Fact]
    public async Task Saved_basket_recovers_on_the_cart_page_without_reloading_or_repricing_an_empty_cart()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync(fixture.WebsiteUrl + Product);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByTestId("persistent-basket")).ToContainTextAsync("£14.00");

        await page.RouteAsync("**/Basket/GetDetails*", FailAsync);
        await page.RouteAsync("**/Error/*", route => route.AbortAsync());
        await page.RouteAsync("**/Home/Error", route => route.AbortAsync());
        await page.GotoAsync(fixture.WebsiteUrl + "/Cart");
        var cart = page.GetByTestId("cart-page");
        await Assertions.Expect(cart.GetByRole(AriaRole.Alert)).ToContainTextAsync("Your items are still saved");
        await Assertions.Expect(cart.Locator(".order-summary")).ToBeHiddenAsync();
        await page.UnrouteAsync("**/Basket/GetDetails*");
        await cart.GetByRole(AriaRole.Button, new() { Name = "Retry" }).ClickAsync();
        await Assertions.Expect(cart.Locator(".total")).ToContainTextAsync("£14.00");

        await page.RouteAsync("**/Basket/GetDetails*", FailAsync);
        await cart.GetByRole(AriaRole.Button, new() { Name = "Clear basket" }).ClickAsync();
        await Assertions.Expect(cart).ToContainTextAsync("Your basket is empty.");
        await Assertions.Expect(cart.Locator(".total")).ToContainTextAsync("£0.00");
        Assert.Equal(fixture.WebsiteUrl + "/Cart", page.Url);
        Assert.Empty(await page.PageErrorsAsync());
    }

    [Fact]
    public async Task Failed_delivery_calculation_blocks_payment_and_retry_preserves_the_address_and_tracking()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync(fixture.WebsiteUrl + Product);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
        await page.GetByTestId("persistent-basket").GetByRole(AriaRole.Link).ClickAsync();
        await page.GetByLabel("Delivery country").SelectOptionAsync("GB");
        var total = page.Locator(".total dd");
        await Assertions.Expect(total).ToHaveTextAsync("£17.50");
        await page.EvaluateAsync("() => { model.name('Demo customer'); }");

        await page.RouteAsync("**/Checkout/GetDetails*", FailAsync);
        await page.GetByLabel("Delivery method").SelectOptionAsync(new SelectOptionValue { Index = 1 });
        var retry = page.GetByTestId("checkout-page").GetByRole(AriaRole.Button, new() { Name = "Retry" });
        await Assertions.Expect(retry).ToBeVisibleAsync();
        await Assertions.Expect(total).ToBeHiddenAsync();
        var payments = 0;
        await page.RouteAsync("**/Checkout/Pay*", route =>
        {
            Interlocked.Increment(ref payments);
            return FailAsync(route);
        });
        await page.EvaluateAsync("""
            () => {
                model.address1("Demo street");
                model.region("Demo region");
                model.town("Demo town");
                model.postalCode("AB1 2CD");
                model.payWithStripe();
            }
            """);

        await page.UnrouteAsync("**/Checkout/GetDetails*");
        await retry.ClickAsync();
        await Assertions.Expect(retry).ToBeHiddenAsync();
        await Assertions.Expect(total).ToBeVisibleAsync();
        await Assertions.Expect(total).ToHaveTextAsync("£21.50");
        Assert.Equal("Demo customer", await page.EvaluateAsync<string>("model.name()"));
        Assert.Equal(0, payments);

        // Only the shopper can start payment again. The browser stub rejects it locally.
        await page.EvaluateAsync("() => model.payWithStripe()");
        await page.WaitForFunctionAsync("() => !model.processing() && model.paymentError().includes('Could not start payment')");
        Assert.Equal(1, payments);
        Assert.Equal(fixture.WebsiteUrl + "/Checkout", page.Url);
        Assert.Empty(await page.PageErrorsAsync());
    }

    [Fact]
    public async Task Unhandled_ajax_failure_uses_the_engine_error_route_only_once()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.RouteAsync("**/broken*", FailAsync);
        await page.GotoAsync(fixture.WebsiteUrl + "/Shop");
        await page.EvaluateAsync("() => { ajax.get('/broken'); }");
        await Assertions.Expect(page.GetByTestId("error-page")).ToBeVisibleAsync();
        Assert.Equal(fixture.WebsiteUrl + "/Error/500", page.Url);

        await page.EvaluateAsync("""
            () => new Promise(resolve => {
                window.onErrorPage = true;
                ajax.get('/broken').always(() => requestAnimationFrame(() => resolve(true)));
            })
            """);
        await page.GetByRole(AriaRole.Link, new() { Name = "Return home" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(fixture.WebsiteUrl + "/");
        Assert.True(await page.EvaluateAsync<bool>("window.onErrorPage === true"));
        Assert.Empty(await page.PageErrorsAsync());
    }
}
