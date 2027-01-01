using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using HypnoTech.Cms.Services.Interfaces;
using HypnoTech.Demo.Admin;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Services;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend;
using HypnoTech.Ecommerce.Frontend.Services;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using DemoWebsiteProgram = HypnoTech.Demo.Website.Program;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class DemoExampleTests : IClassFixture<DemoMongoFixture>
{
    private readonly DemoMongoFixture _mongo;

    public DemoExampleTests(DemoMongoFixture mongo)
    {
        _mongo = mongo;
    }

    [Fact]
    public void Public_example_projects_do_not_reference_cms_web_assemblies()
    {
        var websiteReferences = typeof(DemoWebsiteProgram).Assembly.GetReferencedAssemblies();
        var modelReferences = typeof(Article).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(
            websiteReferences,
            reference => reference.Name.StartsWith("HypnoTech.Cms", StringComparison.Ordinal));
        Assert.DoesNotContain(
            modelReferences,
            reference => reference.Name.StartsWith("HypnoTech.Cms", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Demo_hosts_seed_safe_content_and_preserve_the_navigation_response_contract()
    {
        var databaseName = $"hypnotech_demo_{Guid.NewGuid():N}";
        var uploadPath = Path.Combine(Path.GetTempPath(), $"hypnotech-demo-uploads-{Guid.NewGuid():N}");
        var originalDirectory = Directory.GetCurrentDirectory();
        var cancellationToken = TestContext.Current.CancellationToken;

        try
        {
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            using var host = Program.CreateHostBuilder(
                [
                    $"--Mongo:Server={_mongo.Host}",
                    $"--Mongo:Port={_mongo.Port}",
                    $"--Mongo:Database={databaseName}",
                    $"--UploadPath={uploadPath}",
                    "--Demo:SeedOnStartup=true",
                    "--urls=http://127.0.0.1:0"
                ])
                .ConfigureWebHost(webBuilder => webBuilder
                    .UseContentRoot(AppContext.BaseDirectory)
                    .UseEnvironment(Environments.Development))
                .Build();

            await host.StartAsync(cancellationToken);
            var actions = host.Services.GetRequiredService<IActionDescriptorCollectionProvider>();
            Assert.DoesNotContain(actions.ActionDescriptors.Items,
                action => action.RouteValues["controller"] == "MailingLists");
            Assert.DoesNotContain(host.Services.GetRequiredService<IOptions<Cms.CmsOptions>>().Value.SettingsPages ?? [],
                link => link.Role == "mailinglists");
            await host.StopAsync(cancellationToken);

            var database = new MongoClient($"mongodb://{_mongo.Host}:{_mongo.Port}")
                .GetDatabase(databaseName);
            var user = await database.GetCollection<BsonDocument>("adminusers")
                .Find(Builders<BsonDocument>.Filter.Eq("username", DemoSeeder.AdminUsername))
                .SingleAsync(cancellationToken);

            Assert.StartsWith("$2", user["password"].AsString);
            Assert.DoesNotContain(DemoSeeder.AdminPassword, user.ToJson());
            Assert.Equal(2, await database.GetCollection<BsonDocument>("demoArticles")
                .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken));
            Assert.Equal(3, await database.GetCollection<BsonDocument>("demoArtists")
                .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken));
            Assert.Equal(2, await database.GetCollection<BsonDocument>("demoEvents")
                .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken));
            var legacyArticle = await database.GetCollection<BsonDocument>("demoArticles")
                .Find(new BsonDocument("slug", "a-new-season-after-dark")).SingleAsync(cancellationToken);
            Assert.False(legacyArticle.Contains("seo"));
            using (var scope = host.Services.CreateScope())
            {
                var artists = scope.ServiceProvider.GetRequiredService<ICmsService<Artist>>();
                var artistForm = await artists.BuildAddFormAsync(cancellationToken);
                Assert.Null(artistForm.Seo);
                Assert.Equal("/Cms/Artists/Add", artistForm.PostUrl);
                Assert.Equal(["Name", "Discipline", "Biography", "ImagePath", "Website", "Featured"],
                    artistForm.Controls.Select(field => field.Name));
                var articles = scope.ServiceProvider.GetRequiredService<ICmsService<Article>>();
                var articleForm = await articles.BuildEditFormAsync(legacyArticle["_id"].ToString(), cancellationToken);
                Assert.Equal("A new season after dark - Lantern House", articleForm.Seo.Preview.Title);
                Assert.Equal("/Cms/Articles/Edit", articleForm.PostUrl);
                Assert.Equal(["Id", "Title", "Summary", "Body", "PublishedAt", "HeroImagePath", "Featured", "Slug"],
                    articleForm.Controls.Select(field => field.Name));
            }
            var storedPrint = await database.GetCollection<BsonDocument>("merches")
                .Find(new BsonDocument("slug", "lantern-house-risograph")).SingleAsync(cancellationToken);
            Assert.Equal("64b700000000000000000001", storedPrint["_id"].AsObjectId.ToString());
            Assert.Equal("14.00", storedPrint["price"].AsString);
            Assert.Equal("64b710000000000000000002", storedPrint["options"][1]["_id"].AsObjectId.ToString());
            Assert.NotEmpty(await database.GetCollection<BsonDocument>("merches")
                .Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(cancellationToken));
            Assert.NotEmpty(await database.GetCollection<BsonDocument>("audiotracks")
                .Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(cancellationToken));
            Assert.NotEmpty(await database.GetCollection<BsonDocument>("photoalbums")
                .Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(cancellationToken));
            Assert.Single(await database.GetCollection<BsonDocument>("videos")
                .Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(cancellationToken));
            Assert.Equal(5, await database.GetCollection<BsonDocument>("navbar")
                .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken));
            Assert.True(File.Exists(Path.Combine(uploadPath, "Images", "Demo", "artwork-rose.svg")));
            Assert.True(File.Exists(Path.Combine(uploadPath, "Files", "Demo", "lantern-motion.mp4")));

            var websiteContentRoot = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "../../../../../examples/HypnoTech.Demo.Website"));
            Directory.SetCurrentDirectory(websiteContentRoot);
            using var websiteHost = DemoWebsiteProgram.CreateHostBuilder(
                [
                    $"--Mongo:Server={_mongo.Host}",
                    $"--Mongo:Port={_mongo.Port}",
                    $"--Mongo:Database={databaseName}",
                    $"--UploadPath={uploadPath}",
                    "--GoogleListings:PublishMarkup=true",
                    "--GoogleListings:FeedPath=/merchant.xml",
                    "--Discovery:PublishSitemap=true",
                    "--Discovery:MaxUrls=3",
                    "--Discovery:RobotsRules=User-agent: *",
                    "--urls=http://127.0.0.1:0"
                ])
                .ConfigureWebHost(webBuilder => webBuilder
                    .UseContentRoot(websiteContentRoot)
                    .UseEnvironment(Environments.Development))
                .Build();

            await websiteHost.StartAsync(cancellationToken);
            var websiteAddress = websiteHost.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()
                .Addresses.Single();
            using var client = new HttpClient
            {
                BaseAddress = new Uri(websiteAddress.Replace("127.0.0.1", "localhost", StringComparison.Ordinal))
            };

            using (var response = await client.GetAsync("/mailing-list/unsubscribe", cancellationToken))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            using (var scope = websiteHost.Services.CreateScope())
            {
                await CatalogueQuoteChecks.VerifyAsync(scope.ServiceProvider, database, client, cancellationToken);
            }
            using (var scope = websiteHost.Services.CreateScope())
            {
                await CheckBasketAndCheckoutAsync(scope.ServiceProvider);
            }

            using var preview = await client.GetAsync("/shop/lantern-house-risograph?option=64b710000000000000000002", cancellationToken);
            Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
            var previewHtml = await preview.Content.ReadAsStringAsync(cancellationToken);
            Assert.Contains("application/ld+json", WebUtility.HtmlDecode(previewHtml));
            Assert.DoesNotContain("schema.org/InStock", previewHtml);
            using var invalidSelection = await client.GetAsync("/shop/lantern-house-risograph?option=unknown", cancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, invalidSelection.StatusCode);

            // A preview origin must never advertise the configured public catalogue.
            foreach (var path in new[] { "/sitemap.xml", "/robots.txt", "/articles/unknown", "/merchant.xml" })
            {
                using var missing = await client.GetAsync(path, cancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            }
            using var existing = await client.GetAsync("/articles/a-new-season-after-dark", cancellationToken);
            Assert.Equal(HttpStatusCode.OK, existing.StatusCode);

            using var fullResponse = await client.GetAsync("/Articles", cancellationToken);
            var fullHtml = await fullResponse.Content.ReadAsStringAsync(cancellationToken);
            Assert.Equal(HttpStatusCode.OK, fullResponse.StatusCode);
            Assert.Equal("text/html", fullResponse.Content.Headers.ContentType?.MediaType);
            Assert.Contains("<!doctype html>", fullHtml, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("id=\"content\"", fullHtml, StringComparison.Ordinal);
            Assert.Contains("data-testid=\"persistent-basket\"", fullHtml, StringComparison.Ordinal);
            Assert.Contains("/_content/HypnoTech.Frontend/js/", fullHtml, StringComparison.Ordinal);
            Assert.DoesNotContain("/_content/HypnoTech.Cms/js/", fullHtml, StringComparison.Ordinal);

            Assert.Contains("X-Partial-Request", fullResponse.Headers.Vary);
            Assert.Contains("<title data-hypnotech-meta=\"\">Stories - Lantern House</title>", fullHtml);

            using var partialRequest = new HttpRequestMessage(HttpMethod.Get, "/Articles");
            partialRequest.Headers.TryAddWithoutValidation("X-Partial-Request", "1");
            using var partialResponse = await client.SendAsync(partialRequest, cancellationToken);
            var partialJson = await partialResponse.Content.ReadAsStringAsync(cancellationToken);
            Assert.Equal(HttpStatusCode.OK, partialResponse.StatusCode);
            Assert.Equal("application/json", partialResponse.Content.Headers.ContentType?.MediaType);
            Assert.Contains("X-Partial-Request", partialResponse.Headers.Vary);
            Assert.True(partialResponse.Headers.CacheControl?.NoStore);
            using (var document = JsonDocument.Parse(partialJson))
            {
                var root = document.RootElement;
                var metadata = root.GetProperty("metadata");
                Assert.Equal("Stories - Lantern House", metadata.GetProperty("title").GetString());
                Assert.Contains(metadata.GetProperty("description").GetString(), fullHtml);
                Assert.Contains(metadata.GetProperty("canonicalUrl").GetString(), fullHtml);
                Assert.Contains("\n", root.GetProperty("html").GetString());
                Assert.Equal("Stories", root.GetProperty("title").GetString());
                Assert.Contains("data-testid=\"articles-list\"", root.GetProperty("html").GetString());
                Assert.DoesNotContain("<!doctype", root.GetProperty("html").GetString(), StringComparison.OrdinalIgnoreCase);
                Assert.True(root.TryGetProperty("script", out _));
                Assert.True(root.TryGetProperty("description", out _));
                Assert.Equal(
                    "/articles",
                    new Uri(root.GetProperty("canonicalUrl").GetString()).AbsolutePath);
            }

            using var imageResponse = await client.GetAsync(
                "/Images/Demo/artwork-rose.svg",
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, imageResponse.StatusCode);
            Assert.Equal("image/svg+xml", imageResponse.Content.Headers.ContentType?.MediaType);

            using var fileRequest = new HttpRequestMessage(
                HttpMethod.Get,
                "/Files/Demo/lantern-motion.mp4");
            fileRequest.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 9);
            using var fileResponse = await client.SendAsync(fileRequest, cancellationToken);
            Assert.Equal(HttpStatusCode.PartialContent, fileResponse.StatusCode);
            Assert.Equal(10, (await fileResponse.Content.ReadAsByteArrayAsync(cancellationToken)).Length);

            using var navbarRequest = new HttpRequestMessage(
                HttpMethod.Get,
                "/Api/ClearNavbarCache");
            navbarRequest.Headers.Add("X-Auth-Token", "demo-only-api-key");
            using var navbarResponse = await client.SendAsync(navbarRequest, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, navbarResponse.StatusCode);

            using var cartRequest = new HttpRequestMessage(HttpMethod.Get, "/Cart");
            cartRequest.Headers.TryAddWithoutValidation("X-Partial-Request", "1");
            using var cartResponse = await client.SendAsync(cartRequest, cancellationToken);
            var cartJson = await cartResponse.Content.ReadAsStringAsync(cancellationToken);
            using (var document = JsonDocument.Parse(cartJson))
            {
                Assert.Equal("demoCart", document.RootElement.GetProperty("script").GetString());
            }

            using var checkoutRequest = new HttpRequestMessage(HttpMethod.Get, "/Checkout");
            checkoutRequest.Headers.TryAddWithoutValidation("X-Partial-Request", "1");
            using var checkoutResponse = await client.SendAsync(checkoutRequest, cancellationToken);
            var checkoutHtml = await checkoutResponse.Content.ReadAsStringAsync(cancellationToken);
            Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
            Assert.Equal("text/html", checkoutResponse.Content.Headers.ContentType?.MediaType);
            Assert.Contains("<!doctype html>", checkoutHtml, StringComparison.OrdinalIgnoreCase);

            Assert.True(checkoutResponse.Headers.CacheControl?.NoStore);
            Assert.Contains("content=\"noindex\"", checkoutHtml);
            Assert.DoesNotContain("rel=\"canonical\"", checkoutHtml);
            Assert.DoesNotContain("og:", checkoutHtml);

            foreach (var path in new[] { "/articles?page=2", "/articles?page=0", "/shop/lantern-house-risograph?option=missing", "/Error/500" })
            {
                var expected = path == "/Error/500" ? HttpStatusCode.InternalServerError : HttpStatusCode.NotFound;
                using var direct = await client.GetAsync(path, cancellationToken);
                Assert.Equal(expected, direct.StatusCode);
                var html = await direct.Content.ReadAsStringAsync(cancellationToken);
                Assert.Contains("content=\"noindex\"", html);
                Assert.DoesNotContain("rel=\"canonical\"", html);
                using var request = new HttpRequestMessage(HttpMethod.Get, path);
                request.Headers.TryAddWithoutValidation("X-Partial-Request", "1");
                using var response = await client.SendAsync(request, cancellationToken);
                Assert.Equal(expected, response.StatusCode);
                Assert.True(response.Headers.CacheControl?.NoStore);
                using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                var head = error.RootElement.GetProperty("metadata");
                Assert.Equal("noindex", head.GetProperty("robots").GetString());
                Assert.Null(head.GetProperty("canonicalUrl").GetString());
                Assert.Empty(head.GetProperty("openGraph").EnumerateObject());
                Assert.Empty(head.GetProperty("jsonLd").EnumerateArray());
            }

            await DiscoveryChecks.VerifyAsync(client.BaseAddress, websiteHost.Services, host.Services, cancellationToken);
            await websiteHost.StopAsync(cancellationToken);

            using (var admin = host.Services.CreateScope())
            {
                var cms = admin.ServiceProvider.GetRequiredService<ICmsService<MerchItem>>();
                var posted = await cms.GetByIdAsync("64b700000000000000000001", cancellationToken);
                posted.Gtin = "00123";
                posted.Brand = "forged";
                posted.MerchantListing = null;
                posted.Options.Reverse();
                posted.Options[0].ImagePath = null;
                posted.Options[0].Sku = "forged";
                posted.Options[0].Price = "12.75";
                posted.Options.Add(new() { Name = "New", Sku = "forged" });
                await cms.EditAsync(posted, [], [], [], cancellationToken);

                var saved = await cms.GetByIdAsync(posted.Id, cancellationToken);
                Assert.Equal("00123", saved.Gtin);
                Assert.Equal("Lantern House", saved.Brand);
                Assert.Equal("Include", saved.MerchantListing);
                Assert.Equal("LH-INDIGO", saved.Options[0].Sku);
                Assert.EndsWith("artwork-indigo.svg", saved.Options[0].ImagePath);
                Assert.Equal("12.75", saved.Options[0].Price);
                Assert.Equal("LH-AMBER", saved.Options[1].Sku);
                Assert.Null(saved.Options[2].Sku);
            }

            await database.Client.DropDatabaseAsync(databaseName, cancellationToken);
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            if (Directory.Exists(uploadPath))
            {
                Directory.Delete(uploadPath, true);
            }
        }
    }

    private static async Task CheckBasketAndCheckoutAsync(IServiceProvider services)
    {
        var token = TestContext.Current.CancellationToken;
        const string print = "64b700000000000000000001";
        var summary = new CheckoutSummary
        {
            CountryCode = "GB",
            SpecialDelivery = true,
            Items =
            [
                new() { MerchId = "64b700000000000000000002" },
                new() { MerchId = print, OptionId = "64b710000000000000000002" },
                new() { MerchId = print, OptionId = "64b710000000000000000001" },
                new() { MerchId = print, OptionId = "64b710000000000000000002" }
            ]
        };

        var basket = await services.GetRequiredService<IBasketService>().GetDetailsAsync(summary, token);
        var checkout = await services.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);

        Assert.Equal([1, 2, 1], basket.Items.Select(line => line.Quantity));
        Assert.Equal("Listening room field notes", basket.Items.First().DisplayName);
        Assert.Equal("Lantern House risograph (Amber)", checkout.Items.First().DisplayName);
        Assert.Equal(basket.Items.OrderBy(line => line.DisplayName).Select(line => (line.DisplayName, line.RowPrice)),
            checkout.Items.Select(line => (line.DisplayName, line.RowPrice)));
        Assert.Equal(48.50m, basket.SubTotal);
        Assert.Equal(basket.SubTotal, checkout.SubTotal);
        Assert.Equal(7.50m, checkout.Postage);
        Assert.Equal(4m, checkout.SpecialDeliveryCost);
        Assert.Equal(60m, checkout.Total);

        var promotions = services.GetRequiredService<IPromotionRepository>();
        var indigo = summary.Items[1].OptionId;
        var now = DateTimeOffset.UtcNow;
        var sale = new Promotion
        {
            Name = "Indigo sale",
            Enabled = true,
            DiscountAmount = 20m,
            StartsAt = now.AddDays(-1),
            EndsAt = now.AddDays(1),
            QualifyingProducts = [new() { MerchId = print, OptionId = indigo }],
            MaximumUsesPerOrder = 1
        };
        Assert.Null(await promotions.SavePromotionAsync(sale, token));
        var other = new Promotion
        {
            Name = "Shop sale",
            Enabled = true,
            DiscountType = DiscountType.FixedAmount,
            DiscountAmount = 1m,
            QualifyingProducts = [new() { WholeShop = true }]
        };
        Assert.Null(await promotions.SavePromotionAsync(other, token));

        // These offers must not affect an automatic sale, even if a caller supplies a code.
        var reservations = services.GetRequiredService<IPromotionOrderRepository>();
        summary.PromotionCode = "SECRET";
        foreach (var excluded in new Promotion[]
        {
            new() { StartsAt = now.AddDays(2) },
            new() { EndsAt = now.AddDays(-2) },
            new() { Code = "OTHER" },
            new() { MaximumTotalUses = 1 },
            new() { Type = PromotionType.MoneyOff, Code = "SECRET", MaximumTotalUses = 1 },
            new() { Type = PromotionType.BuyXGetY, MaximumTotalUses = 1, RewardProducts = [new() { WholeShop = true }] }
        })
        {
            excluded.Name = "Excluded";
            excluded.Enabled = true;
            excluded.DiscountAmount = 90m;
            excluded.QualifyingProducts = [new() { WholeShop = true }];
            Assert.Null(await promotions.SavePromotionAsync(excluded, token));
            if (excluded.MaximumTotalUses != null)
            {
                Assert.True(await reservations.TryReservePromotionsAsync(excluded.Id, [excluded.Id], token));
            }
        }

        basket = await services.GetRequiredService<IBasketService>().GetDetailsAsync(summary, token);
        checkout = await services.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);
        Assert.Equal(48.50m, basket.OriginalSubTotal);
        Assert.Equal(5.80m, basket.Discount);
        Assert.Equal(42.70m, basket.SubTotal);
        Assert.Equal(4, basket.Items.Count);
        Assert.Equal(11.20m, Assert.Single(basket.Items, i => i.PromotionId == sale.Id).UnitPrice);
        Assert.Equal(basket.SubTotal, checkout.SubTotal);
        Assert.Equal(basket.Discount, checkout.Discount);
        Assert.Equal(7.50m, checkout.Postage);
        Assert.Equal(4m, checkout.SpecialDeliveryCost);
        Assert.Equal(54.20m, checkout.Total);

        var disabled = new PromotionService(Options.Create(new ECommerceOptions()), promotions);
        var merch = services.GetRequiredService<IMerchRepository>();
        var catalogue = await merch.GetMerchFlattenedAsync(token);
        var fullPrice = await disabled.CalculateAsync(new BasketPricing(summary, catalogue), token);
        Assert.Equal(48.50m, fullPrice.SubTotal);
        var product = catalogue.Single(p => p.Id == print);
        Assert.All(await disabled.GetProductPricesAsync(product, token), item => Assert.Equal(14m, item.UnitPrice));

        sale.RequiredQuantity = 2;
        sale.MaximumUsesPerOrder = 2;
        Assert.Null(await promotions.SavePromotionAsync(sale, token));
        var pricing = services.GetRequiredService<IPromotionService>();
        var cards = await pricing.GetProductPricesAsync(product, token);
        Assert.All(cards, item => Assert.Equal(13m, item.UnitPrice));
        var qualified = await pricing.CalculateAsync(new BasketPricing(summary, catalogue), token);
        Assert.Equal(7.60m, qualified.Discount);

        var code = new Promotion
        {
            Name = "Mailing list",
            Code = "SAVE10",
            Type = PromotionType.MoneyOff,
            DiscountAmount = 10m,
            DiscountType = DiscountType.FixedAmount,
            QualifyingProducts = [new() { WholeShop = true }],
            MinimumSpend = 25m,
            Enabled = true
        };
        Assert.Null(await promotions.SavePromotionAsync(code, token));
        summary.PromotionCode = " save10 ";
        summary.Items = [summary.Items[1], summary.Items[2]];
        basket = await services.GetRequiredService<IBasketService>().GetDetailsAsync(summary, token);
        checkout = await services.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);
        Assert.Equal("SAVE10", basket.AppliedPromotionCode);
        Assert.Equal(basket.AppliedPromotionCode, checkout.AppliedPromotionCode);
        Assert.Equal(basket.PromotionCodeMessage, checkout.PromotionCodeMessage);
        Assert.Equal(10m, checkout.Discount);
        Assert.Equal(26.50m, checkout.Total);
        Assert.Equal(4m, checkout.SpecialDeliveryCost);
        Assert.Equal(4.50m, checkout.Postage);
        Assert.Null((await disabled.CalculateAsync(new BasketPricing(summary, catalogue), token)).AppliedPromotionCode);
        summary.Items.RemoveAt(1);
        code.MinimumSpend = 16;
        Assert.Null(await promotions.SavePromotionAsync(code, token));
        checkout = await services.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);
        Assert.Null(checkout.AppliedPromotionCode);
        Assert.Contains("£2.00", checkout.PromotionCodeMessage);
        Assert.Equal(1m, checkout.Discount);

        foreach (var promotion in await promotions.GetPromotionsAsync(token))
        {
            await promotions.RemovePromotionAsync(promotion.Id, token);
        }

        var pair = new Promotion
        {
            Name = "Print and notes",
            Enabled = true,
            Type = PromotionType.BuyXGetY,
            DiscountAmount = 50m,
            MaximumUsesPerOrder = 1,
            QualifyingProducts = [new() { MerchId = print, OptionId = indigo }],
            RewardProducts = [new() { MerchId = "64b700000000000000000002" }]
        };
        Assert.Null(await promotions.SavePromotionAsync(pair, token));
        summary.PromotionCode = null;
        var notes = new BasketItemSummary { MerchId = pair.RewardProducts.Single().MerchId };
        summary.Items.Add(notes);
        summary.Items.Add(notes);
        basket = await services.GetRequiredService<IBasketService>().GetDetailsAsync(summary, token);
        checkout = await services.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);
        Assert.Equal(3.25m, basket.Discount);
        Assert.Equal(23.75m, basket.SubTotal);
        Assert.Equal(basket.SubTotal, checkout.SubTotal);
        Assert.Equal(6m, checkout.Postage);
        Assert.Equal(4m, checkout.SpecialDeliveryCost);
        Assert.Equal(33.75m, checkout.Total);
        Assert.Equal(3.25m, Assert.Single(checkout.Items, i => i.UnitDiscount > 0).UnitPrice);
        Assert.Equal(0m, (await disabled.CalculateAsync(new BasketPricing(summary, catalogue), token)).Discount);
        summary.Items.RemoveAt(0);
        checkout = await services.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);
        Assert.Equal(13m, checkout.SubTotal);
        Assert.Equal(0m, checkout.Discount);
        await promotions.RemovePromotionAsync(pair.Id, token);
    }

    [Theory]
    [InlineData("/Checkout/Pay")]
    [InlineData("/checkout/pay/anything")]
    [InlineData("/Checkout/Complete")]
    [InlineData("/Checkout/Cancelled")]
    public void Real_payment_paths_are_blocked(string path)
    {
        Assert.True(DemoPaymentSafety.IsRealPaymentPath(path));
    }

    [Theory]
    [InlineData("/Basket/GetDetails")]
    [InlineData("/Checkout/GetDetails")]
    [InlineData("/Checkout")]
    [InlineData("/Shop")]
    public void Safe_basket_and_checkout_paths_remain_available(string path)
    {
        Assert.False(DemoPaymentSafety.IsRealPaymentPath(path));
    }
}
