using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class AnalyticsEventTests(DemoEndToEndFixture fixture) : DemoPageTest(fixture)
{
    private const string Product = "/shop/lantern-house-risograph";

    private static Task<string[]> RecordedAsync(IPage page) =>
        page.EvaluateAsync<string[]>("window.demoEvents");

    [Fact]
    public Task Product_views_are_per_navigation_and_observer_failures_do_not_break_the_basket() =>
        RunJourneyAsync(nameof(Product_views_are_per_navigation_and_observer_failures_do_not_break_the_basket), async page =>
        {
            await page.GotoAsync(Fixture.WebsiteUrl + Product + "?utm_source=private");
            await page.WaitForFunctionAsync("() => window.demoEvents?.includes('product:viewed')");
            Assert.Equal(["page:viewed", "product:viewed"], await RecordedAsync(page));
            await page.GotoAsync(Fixture.WebsiteUrl + "/Shop");
            await page.WaitForFunctionAsync("() => window.demoEvents?.length");
            await page.EvaluateAsync("""
                () => {
                    window.observed = [];
                    for (const name of ["page:viewed", "product:viewed", "cart:itemAdded"]) {
                        events.on(name, () => { throw new Error("observer"); });
                        events.on(name, async () => { throw new Error("async observer"); });
                        events.on(name, (...args) => observed.push([name, args.length, document.title]));
                    }
                }
                """);
            await page.GetByRole(AriaRole.Link, new() { Name = "Lantern House risograph", Exact = true }).ClickAsync();
            await page.GetByLabel("Choose an option").SelectOptionAsync(new SelectOptionValue { Label = "Indigo" });
            await page.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
            await Assertions.Expect(page.GetByTestId("persistent-basket")).ToContainTextAsync("Lantern House risograph");
            Assert.Equal(["page:viewed", "page:viewed", "product:viewed", "cart:itemAdded"], await RecordedAsync(page));
            Assert.True(await page.EvaluateAsync<bool>("""
                () => observed.length === 3 && observed.every(([, count, title]) => count === 0 && title === document.title)
                """));
            await page.EvaluateAsync("""
                () => {
                    window.dispatchEvent(new PageTransitionEvent("pagehide", { persisted: true }));
                    window.dispatchEvent(new PageTransitionEvent("pageshow", { persisted: true }));
                }
                """);
            Assert.Equal(["page:viewed", "page:viewed", "product:viewed", "cart:itemAdded"], await RecordedAsync(page));
        });

    [Fact]
    public Task Direct_add_checkout_and_quantity_changes_count_actions_and_ignore_refreshes() =>
        RunJourneyAsync(nameof(Direct_add_checkout_and_quantity_changes_count_actions_and_ignore_refreshes), async page =>
        {
            await page.GotoAsync(Fixture.WebsiteUrl + "/Checkout");
            await page.WaitForFunctionAsync("() => window.demoEvents?.length");
            Assert.Equal(["page:viewed"], await RecordedAsync(page));
            await page.GotoAsync(Fixture.WebsiteUrl + "/Shop");
            await page.WaitForFunctionAsync("() => window.demoEvents?.length");
            await page.EvaluateAsync("""
                () => {
                    events.trigger("cart:addItem", { merchId: "64b700000000000000000001", optionId: "64b710000000000000000002" });
                    events.trigger("cart:updated");
                }
                """);
            Assert.Equal(["page:viewed", "cart:itemAdded"], await RecordedAsync(page));
            await page.GotoAsync(Fixture.WebsiteUrl + "/Checkout");
            await page.WaitForFunctionAsync("() => window.demoEvents?.includes('checkout:started')");
            await page.EvaluateAsync("() => events.trigger('cart:updated')");
            var checkout = page.GetByTestId("checkout-page");
            var quantity = checkout.Locator(".quantity-controls span");
            await checkout.GetByLabel("Increase quantity").ClickAsync();
            await Assertions.Expect(quantity).ToHaveTextAsync("2");
            await checkout.GetByLabel("Reduce quantity").ClickAsync();
            await Assertions.Expect(quantity).ToHaveTextAsync("1");
            await checkout.GetByText("Clear basket", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(quantity).ToHaveCountAsync(0);
            await page.EvaluateAsync("() => cartModel.clearCart()");
            Assert.Equal(["page:viewed", "checkout:started", "cart:itemAdded", "cart:itemRemoved", "cart:itemRemoved"],
                await RecordedAsync(page));
        });

    [Fact]
    public Task A_blocked_cookie_write_does_not_count_as_an_addition() =>
        RunJourneyAsync(nameof(A_blocked_cookie_write_does_not_count_as_an_addition), async page =>
        {
            await page.GotoAsync(Fixture.WebsiteUrl + "/Shop");
            await page.WaitForFunctionAsync("() => window.demoEvents?.length");
            await page.EvaluateAsync("""
                () => {
                    Cookies.set = () => {};
                    events.trigger("cart:addItem", { merchId: "blocked" });
                }
                """);
            Assert.Equal(["page:viewed"], await RecordedAsync(page));
        });

    [Fact]
    public Task Cart_commands_keep_their_original_payloads_and_synchronous_order() =>
        RunJourneyAsync(nameof(Cart_commands_keep_their_original_payloads_and_synchronous_order), async page =>
        {
            await page.GotoAsync(Fixture.WebsiteUrl + Product);
            await page.WaitForFunctionAsync("() => window.demoEvents?.includes('product:viewed')");
            var observed = await page.EvaluateAsync<string[]>("""
                () => {
                    const log = [];
                    const item = { merchId: "64b700000000000000000001", optionId: "64b710000000000000000002" };
                    events.on("cart:updated", () => log.push("updated:" + readCartFromCookie().length));
                    events.on("cart:emptied", () => log.push("empty"));
                    events.on("cart:addItem", payload => log.push(payload === item ? "original" : "changed"));
                    events.trigger("cart:addItem", item);
                    events.trigger("cart:updated");
                    events.trigger("cart:clear");
                    return log;
                }
                """);
            Assert.Equal(["page:viewed", "product:viewed", "cart:itemAdded"], await RecordedAsync(page));
            Assert.Equal(["updated:1", "original", "updated:1", "updated:0", "empty"], observed);
        });
}
