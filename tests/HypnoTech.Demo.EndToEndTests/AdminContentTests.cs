using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class AdminContentTests : DemoPageTest
{
    private static readonly byte[] TestImage = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    public AdminContentTests(DemoEndToEndFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public Task Mailing_list_editor_uploads_a_cover_and_previews_the_branded_email() =>
        RunJourneyAsync(nameof(Mailing_list_editor_uploads_a_cover_and_previews_the_branded_email), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/MailingLists");
            await page.GetByText("Write an update").ClickAsync();
            await page.GetByLabel("Subject").FillAsync("New release");
            var editor = page.FrameLocator("#message_ifr").Locator("body");
            await editor.FillAsync("Out now");
            await editor.SelectTextAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Bold", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Add Image" }).ClickAsync();
            await page.Locator("#tinymce-image-upload-file").SetInputFilesAsync(new FilePayload
            {
                Name = "album cover.png",
                MimeType = "image/png",
                Buffer = TestImage
            });
            await page.GetByLabel("Image description").FillAsync("Release artwork");
            await page.Locator("#tinymce-image-upload-form button[type=submit]").ClickAsync();
            await Assertions.Expect(editor.Locator("img")).ToHaveCountAsync(1);
            await page.GetByText("Review before sending").ClickAsync();
            var preview = page.Locator("iframe[title='Email preview']");
            var html = await preview.GetAttributeAsync("srcdoc");
            Assert.Contains("Lantern House", html);
            Assert.Contains("<strong>Out now", html);
            Assert.Contains("alt=\"Release artwork\"", html);
            Assert.Contains(Fixture.WebsiteUrl + "/Images/MailingList/", html);
            await page.WaitForFunctionAsync("() => document.querySelector('iframe').contentDocument.querySelector('img')?.naturalWidth > 0");
            await page.GetByText("Edit", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(editor.Locator("img")).ToHaveCountAsync(1);
        }, captureDomSnapshots: false); // The email sandbox blocks Playwright's snapshot script.

    [Fact]
    public Task Variant_edits_reprice_the_linked_product_and_stale_baskets_can_recover() =>
        RunJourneyAsync(nameof(Variant_edits_reprice_the_linked_product_and_stale_baskets_can_recover), async page =>
        {
            await LoginAsync(page);
            var list = $"{Fixture.AdminUrl}/Cms/Merch";
            await page.GotoAsync(list);
            await RowFor(page, "Listening room field notes").Locator("a:has(.fa-pen)").ClickAsync();
            await Assertions.Expect(page.Locator("select[name=Availability]")).ToHaveValueAsync("");

            async Task EditAsync(string price, string availability)
            {
                await page.GotoAsync(list);
                await RowFor(page, "Lantern House risograph").Locator("a:has(.fa-pen)").ClickAsync();
                await Assertions.Expect(page.Locator("select[name=Availability]")).ToHaveValueAsync("InStock");
                await RowFor(page, "Indigo").GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
                var dialog = page.GetByRole(AriaRole.Dialog);
                await Assertions.Expect(page.GetByLabel("Barcode")).ToBeVisibleAsync();
                await Assertions.Expect(page.Locator("input[name=Brand], input[name$='.Sku'], input[name$='.ImagePath']")).ToHaveCountAsync(0);
                await Assertions.Expect(dialog.GetByLabel("SKU")).ToHaveCountAsync(0);
                await Assertions.Expect(dialog.GetByLabel("Colour")).ToHaveValueAsync("Indigo");
                await dialog.GetByLabel("Price override (GBP)").FillAsync(price);
                await dialog.GetByLabel("Sold out").SetCheckedAsync(availability == "SoldOut");
                await dialog.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes", Exact = true }).ClickAsync();
                await Assertions.Expect(page).ToHaveURLAsync(list);
            }

            var shop = await page.Context.NewPageAsync();
            const string id = "64b710000000000000000002";
            var url = $"{Fixture.WebsiteUrl}/shop/lantern-house-risograph?option={id}";
            try
            {
                await EditAsync("16.25", "");
                await shop.GotoAsync(url);
                await Assertions.Expect(shop.GetByLabel("Choose an option")).ToHaveValueAsync(id);
                await Assertions.Expect(shop.Locator("[data-product-image]")).ToHaveAttributeAsync("src", "/Images/Demo/artwork-indigo.svg");
                await Assertions.Expect(shop.Locator("[data-option-price]:visible")).ToContainTextAsync("£16.25");
                var add = shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true });
                await add.ClickAsync();
                await Assertions.Expect(shop.GetByTestId("persistent-basket")).ToContainTextAsync("£16.25");
                await EditAsync("16.25", "SoldOut");
                await shop.GotoAsync(url);
                await Assertions.Expect(add).ToBeDisabledAsync();
                await Assertions.Expect(shop.Locator("[data-option-price]:visible")).ToHaveTextAsync("Sold out");
                await shop.GetByLabel("Choose an option").SelectOptionAsync(new SelectOptionValue { Label = "Amber" });
                await Assertions.Expect(add).ToBeEnabledAsync();
                await add.ClickAsync();
                await shop.GotoAsync($"{Fixture.WebsiteUrl}/Checkout");
                var checkout = shop.GetByTestId("checkout-page");
                await Assertions.Expect(checkout.GetByText("Remove unavailable items")).ToBeVisibleAsync();
                Assert.Equal(["page:viewed"], await shop.EvaluateAsync<string[]>("demoEvents"));
                await checkout.GetByText("Remove unavailable items").ClickAsync();
                await shop.WaitForFunctionAsync("() => demoEvents.includes('checkout:started')");
                Assert.Equal(["page:viewed", "cart:itemRemoved", "checkout:started"], await shop.EvaluateAsync<string[]>("demoEvents"));
                await Assertions.Expect(checkout.GetByText("Remove unavailable items")).ToBeHiddenAsync();
                await Assertions.Expect(checkout).ToContainTextAsync("Lantern House risograph (Amber)");
            }
            finally
            {
                await EditAsync("", "");
                await shop.CloseAsync();
            }
        });

    [Fact]
    public Task Dynamic_CMS_item_can_be_validated_created_uploaded_edited_searched_duplicated_and_removed() =>
        RunJourneyAsync(
            nameof(Dynamic_CMS_item_can_be_validated_created_uploaded_edited_searched_duplicated_and_removed),
            async page =>
            {
                var suffix = Guid.NewGuid().ToString("N")[..8];
                var searchTerm = $"Playwright story {suffix}";
                var originalTitle = searchTerm;
                var editedTitle = $"{searchTerm} edited";
                var duplicateTitle = $"{searchTerm} copy";

                await LoginAsync(page);
                await page.GotoAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await page.GetByRole(AriaRole.Link, new() { Name = "Add Article", Exact = true }).ClickAsync();

                await page.GetByLabel("Title", new() { Exact = true }).FillAsync(originalTitle);
                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes", Exact = true }).ClickAsync();

                await Assertions.Expect(page.GetByText("Summary is required.", new() { Exact = true }))
                    .ToBeVisibleAsync();
                await Assertions.Expect(page.GetByText("Body is required.", new() { Exact = true }))
                    .ToBeVisibleAsync();
                await Assertions.Expect(page.GetByLabel("Title", new() { Exact = true }))
                    .ToHaveValueAsync(originalTitle);

                await page.GetByLabel("Summary", new() { Exact = true })
                    .FillAsync("A synthetic article authored by the browser characterization suite.");
                await page.FrameLocator("iframe.tox-edit-area__iframe").Locator("body")
                    .FillAsync("This body verifies that the dynamic rich-text CMS control remains usable.");
                await page.GetByLabel("PublishedAt", new() { Exact = true }).FillAsync("2026-11-06");
                await page.GetByLabel("Hero image", new() { Exact = true }).SetInputFilesAsync(new FilePayload
                {
                    Name = $"playwright-{suffix}.png",
                    MimeType = "image/png",
                    Buffer = TestImage
                });
                await Assertions.Expect(page.Locator("input[name=AddedFiles]")).ToHaveCountAsync(1);

                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes", Exact = true }).ClickAsync();
                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await Assertions.Expect(page.GetByRole(AriaRole.Alert))
                    .ToContainTextAsync($"Added '{originalTitle}'");

                await SearchAsync(page, searchTerm);
                var row = RowFor(page, originalTitle);
                await Assertions.Expect(row).ToBeVisibleAsync();
                await row.Locator("a:has(.fa-pen)").ClickAsync();
                var editor = page.Locator("[data-seo-editor]");
                await Assertions.Expect(editor.Locator("#seo-title")).ToBeHiddenAsync();
                await editor.Locator("summary").First.ClickAsync();
                await Assertions.Expect(editor.Locator("[data-preview-title]")).ToHaveTextAsync(originalTitle + " - Lantern House");
                await page.GetByLabel("Title", new() { Exact = true }).FillAsync(editedTitle);
                await page.GetByLabel("Search title").FillAsync("After hours");
                await page.GetByLabel("Search description").FillAsync("Doors &amp; music");
                await editor.GetByText("Update preview").ClickAsync();
                await Assertions.Expect(editor.Locator("[data-preview-title]")).ToHaveTextAsync("After hours - Lantern House");
                await Assertions.Expect(editor.Locator("[data-preview-description]")).ToHaveTextAsync("Doors & music");
                await Assertions.Expect(editor.Locator("[data-preview-count]")).ToHaveTextAsync("27");
                await editor.GetByText("Image descriptions and sharing").ClickAsync();
                await editor.Locator("#image-alt").FillAsync("Blue and orange lights");
                await editor.Locator("#image-caption").FillAsync("On the stage");
                await using (var original = await page.Context.NewPageAsync())
                {
                    await original.GotoAsync($"{Fixture.WebsiteUrl}/articles/playwright-story-{suffix}");
                    await Assertions.Expect(original).ToHaveTitleAsync(originalTitle + " - Lantern House");
                }
                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes", Exact = true }).ClickAsync();
                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await Assertions.Expect(page.GetByRole(AriaRole.Alert))
                    .ToContainTextAsync($"Updated '{editedTitle}'");

                await page.GotoAsync($"{Fixture.WebsiteUrl}/Articles");
                var publicArticle = page.Locator("article").Filter(new() { HasText = editedTitle });
                await Assertions.Expect(publicArticle).ToBeVisibleAsync();
                await Assertions.Expect(publicArticle.Locator("img")).ToHaveAttributeAsync("src", new System.Text.RegularExpressions.Regex("DemoArticles"));
                await publicArticle.GetByRole(AriaRole.Link, new() { Name = editedTitle, Exact = true }).ClickAsync();
                await Assertions.Expect(page.GetByTestId("article-detail")).ToContainTextAsync(editedTitle);
                Assert.EndsWith($"/articles/playwright-story-{suffix}", page.Url);
                await Assertions.Expect(page).ToHaveTitleAsync("After hours - Lantern House");
                await Assertions.Expect(page.Locator("meta[name=Description]")).ToHaveAttributeAsync("content", "Doors & music");
                await Assertions.Expect(page.Locator("meta[property='og:image:width']")).ToHaveAttributeAsync("content", "1");
                await Assertions.Expect(page.Locator("img.feature-image")).ToHaveAttributeAsync("alt", "Blue and orange lights");
                await Assertions.Expect(page.GetByText("On the stage")).ToBeVisibleAsync();
                await page.ReloadAsync();
                await Assertions.Expect(page).ToHaveTitleAsync("After hours - Lantern House");
                await page.GotoAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await SearchAsync(page, searchTerm);
                await RowFor(page, editedTitle).Locator("a:has(.fa-pen)").ClickAsync();
                await editor.Locator("summary").First.ClickAsync();
                await page.GetByLabel("Search title").ClearAsync();
                await page.GetByLabel("Search description").ClearAsync();
                await editor.GetByText("Advanced URL and search settings").ClickAsync();
                await editor.Locator("#seo-slug").FillAsync("inside-the-listening-room");
                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes" }).ClickAsync();
                await Assertions.Expect(editor.Locator("[data-preview-error]")).ToContainTextAsync("already");
                await editor.Locator("#seo-slug").FillAsync("after-hours-" + suffix);
                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes" }).ClickAsync();
                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await page.GotoAsync($"{Fixture.WebsiteUrl}/articles/playwright-story-{suffix}");
                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.WebsiteUrl}/articles/after-hours-{suffix}");
                await Assertions.Expect(page).ToHaveTitleAsync(editedTitle + " - Lantern House");

                await page.GotoAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await SearchAsync(page, searchTerm);
                row = RowFor(page, editedTitle);
                await row.Locator("a:has(.fa-copy)").ClickAsync();
                await page.GetByLabel("Title", new() { Exact = true }).FillAsync(duplicateTitle);
                await page.GetByRole(AriaRole.Button, new() { Name = "Save Changes", Exact = true }).ClickAsync();
                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.AdminUrl}/Cms/Articles");
                await Assertions.Expect(page.GetByRole(AriaRole.Alert))
                    .ToContainTextAsync($"Added '{duplicateTitle}'");

                await SearchAsync(page, searchTerm);
                await Assertions.Expect(RowFor(page, editedTitle)).ToBeVisibleAsync();
                await Assertions.Expect(RowFor(page, duplicateTitle)).ToBeVisibleAsync();

                await RemoveAsync(page, duplicateTitle, searchTerm);
                await RemoveAsync(page, editedTitle, searchTerm);
                await Assertions.Expect(page.Locator("tbody")).ToContainTextAsync("No items were added yet");
            });

    [Fact]
    public Task Schedule_dialog_uses_custom_labels_and_preserves_the_nested_bindings() =>
        RunJourneyAsync(nameof(Schedule_dialog_uses_custom_labels_and_preserves_the_nested_bindings), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Cms/Events");
            await RowFor(page, "Signals in the Glass").Locator("a:has(.fa-pen)").ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Add Schedule item" }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog);
            var save = dialog.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
            await save.ClickAsync();
            await Assertions.Expect(dialog).ToContainTextAsync("Start time is required");
            await Assertions.Expect(dialog).ToContainTextAsync("Title is required");
            await dialog.GetByLabel("Start time").FillAsync("21:15");
            await dialog.GetByLabel("Title").FillAsync("Questions");
            await dialog.GetByLabel("Session format").SelectOptionAsync("Discussion");
            await save.ClickAsync();
            await Assertions.Expect(dialog).ToBeHiddenAsync();
            await Assertions.Expect(page.Locator("input[name='Schedule[2].Time']")).ToHaveValueAsync("21:15");
            await Assertions.Expect(page.Locator("input[name='Schedule[2].Format']")).ToHaveValueAsync("Discussion");

            await RowFor(page, "21:15").GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
            await Assertions.Expect(dialog.GetByLabel("Start time")).ToHaveValueAsync("21:15");
            await Assertions.Expect(dialog.GetByLabel("Session format")).ToHaveValueAsync("Discussion");
            await dialog.GetByLabel("Start time").FillAsync("21:30");
            await save.ClickAsync();
            await Assertions.Expect(page.Locator("input[name='Schedule[2].Time']")).ToHaveValueAsync("21:30");
        });

    [Fact]
    public Task Ordered_CMS_items_can_move_and_seed_order_is_restored() =>
        RunJourneyAsync(
            nameof(Ordered_CMS_items_can_move_and_seed_order_is_restored),
            async page =>
            {
                await LoginAsync(page);
                await page.GotoAsync($"{Fixture.AdminUrl}/Cms/Artists");

                await AssertFirstArtistsAsync(page, "Mara Vale", "Jon Bell");
                await page.Locator("tbody tr").First.Locator("a:has(.fa-arrow-down)").ClickAsync();
                await AssertFirstArtistsAsync(page, "Jon Bell", "Mara Vale");

                await page.Locator("tbody tr").Nth(1).Locator("a:has(.fa-arrow-up)").ClickAsync();
                await AssertFirstArtistsAsync(page, "Mara Vale", "Jon Bell");
            });

    private static ILocator RowFor(IPage page, string title) =>
        page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = title });

    private static async Task SearchAsync(IPage page, string searchTerm)
    {
        await page.Locator("#search-text")
            .EvaluateAsync("(element, value) => element.value = value", searchTerm);
        await page.Locator("#input-search").ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("[?&]search="));
    }

    private static async Task RemoveAsync(IPage page, string title, string searchTerm)
    {
        var row = RowFor(page, title);
        await row.Locator("button:has(.fa-times)").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete item", Exact = true }).ClickAsync();
        await SearchAsync(page, searchTerm);
        await Assertions.Expect(RowFor(page, title)).ToHaveCountAsync(0);
    }

    private static async Task AssertFirstArtistsAsync(IPage page, string first, string second)
    {
        var names = await page.Locator("tbody tr td:first-child").AllTextContentsAsync();
        Assert.Equal(new[] { first, second }, names.Take(2));
    }
}
