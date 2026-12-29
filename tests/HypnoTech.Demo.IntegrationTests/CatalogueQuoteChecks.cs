using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HtmlAgilityPack;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Services;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

internal static class CatalogueQuoteChecks
{
    public static async Task VerifyAsync(IServiceProvider services, IMongoDatabase db, HttpClient client, CancellationToken token)
    {
        const string print = "64b700000000000000000001";
        const string indigo = "64b710000000000000000002";
        var unit = new BasketItemSummary { MerchId = print, OptionId = indigo };
        var summary = new CheckoutSummary { Items = [unit], CountryCode = "GB", SpecialDelivery = true };
        var catalogue = services.GetRequiredService<ICatalogueQuoteService>();
        var promotions = services.GetRequiredService<IPromotionRepository>();
        var checkout = services.GetRequiredService<ICheckoutService>();
        var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var sale = new Promotion
        {
            Name = "Last print sale",
            Enabled = true,
            DiscountAmount = 25m,
            QualifyingProducts = [new() { MerchId = print, OptionId = indigo }],
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddHours(1),
            MaximumTotalUses = 1
        };
        var delivery = new Promotion
        {
            Name = "Standard delivery",
            Enabled = true,
            Type = PromotionType.FreeDelivery,
            MinimumSpend = 11
        };
        var offers = new Promotion[]
        {
            sale, delivery,
            new() { Name = "Code", Enabled = true, Code = "SECRET", DiscountAmount = 80,
                QualifyingProducts = [new() { WholeShop = true }] },
            new() { Name = "Two", Enabled = true, RequiredQuantity = 2, DiscountAmount = 90,
                QualifyingProducts = [new() { WholeShop = true }] }
        };
        foreach (var offer in offers)
        {
            Assert.Null(await promotions.SavePromotionAsync(offer, token));
        }

        var options = services.GetRequiredService<IOptions<CatalogueOptions>>().Value;
        options.HistoricalMerchantId = item => item.Option?.Id == indigo ? "existing-42" : null;
        async Task<CatalogueQuote> QuoteAsync(DateTimeOffset at) =>
            Assert.Single(await catalogue.QuoteAsync([unit], "GB", at, token));

        async Task<string> ProductPriceAsync(string pendingCookie = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/shop/lantern-house-risograph?option=" + indigo);
            if (pendingCookie != null)
            {
                request.Headers.Add("Cookie", pendingCookie);
            }
            using var response = await client.SendAsync(request, token);
            response.EnsureSuccessStatusCode();
            var page = new HtmlDocument();
            page.LoadHtml(await response.Content.ReadAsStringAsync(token));
            var selected = page.DocumentNode.SelectSingleNode($"//*[@data-option-price='{indigo}' and not(@hidden)]");
            Assert.NotNull(selected);
            return WebUtility.HtmlDecode(selected.InnerText).Trim();
        }

        var batch = await catalogue.QuoteAsync([unit, new() { MerchId = "64b700000000000000000002" },
            new() { MerchId = print }, new() { MerchId = print, OptionId = "unknown" }], "GB", now, token);
        var current = batch[0];
        using var canonical = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = client.BaseAddress };
        canonical.DefaultRequestHeaders.Host = "localhost:5100";
        await MerchantChecks.VerifyVariantAsync(canonical, current, token);
        Assert.True(current.CanPublish, current.PublicationIssue);
        Assert.Equal("existing-42", current.MerchantId);
        Assert.Equal("LH-INDIGO", current.Selection.Sku);
        Assert.Equal("A3", current.Selection.Size);
        Assert.EndsWith("artwork-indigo.svg", current.Selection.ImagePath);
        Assert.Equal("GBP", current.Currency);
        Assert.Equal(14m, current.RegularPrice);
        Assert.Equal(10.50m, current.CurrentPrice);
        Assert.Contains("£10.50", await ProductPriceAsync());
        Assert.Equal(sale.StartsAt, current.SaleStartsAt);
        Assert.Equal(sale.EndsAt, current.SaleEndsAt);
        Assert.Equal(3.50m, current.StandardDelivery);
        Assert.Equal("Lantern House", batch[1].Selection.Brand);
        Assert.Equal("New", batch[1].Selection.Condition);
        Assert.Null(batch[1].Available);
        Assert.True(batch[1].Selection.CanBuy);
        Assert.All(batch.Skip(1), quote => Assert.False(quote.CanPublish));
        Assert.Equal(14m, (await QuoteAsync(sale.StartsAt.Value.AddSeconds(-1))).CurrentPrice);
        Assert.Equal(10.50m, (await QuoteAsync(sale.StartsAt.Value)).CurrentPrice);
        Assert.Equal(14m, (await QuoteAsync(sale.EndsAt.Value)).CurrentPrice);

        var product = await services.GetRequiredService<IMerchRepository>().GetMerchItemAsync("lantern-house-risograph", token);
        var prices = await services.GetRequiredService<IPromotionService>().GetProductPricesAsync(product, token);
        Assert.Equal(current.CurrentPrice, prices.Single(line => line.Summary.OptionId == indigo).UnitPrice);
        var details = await checkout.GetCheckoutDetailsAsync(summary, token);
        Assert.Equal(current.CurrentPrice, details.SubTotal);
        Assert.Equal(current.StandardDelivery, details.Postage);
        Assert.True(details.SpecialDeliveryCost > 0);
        delivery.MinimumSpend = 10.50m;
        Assert.Null(await promotions.SavePromotionAsync(delivery, token));
        Assert.Equal(0m, (await QuoteAsync(now)).StandardDelivery);
        Assert.Equal(0m, (await checkout.GetCheckoutDetailsAsync(summary, token)).Postage);

        var orders = services.GetRequiredService<IPromotionOrderRepository>();
        const string session = "cs_test_reserved";
        Assert.True(await orders.TryReservePromotionsAsync(session, [sale.Id], token));
        await orders.SaveOrderAsync(new Order
        {
            PaymentId = session,
            Status = "CREATED",
            Items = [],
            PromotionReservationId = session,
            Address = new() { CountryCode = "GB" }
        }, token);
        var anonymous = await QuoteAsync(now);
        Assert.Equal(14m, anonymous.CurrentPrice);
        Assert.Equal("£14.00", await ProductPriceAsync());
        var accessor = services.GetRequiredService<IHttpContextAccessor>();
        var protector = services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("HypnoTech.Ecommerce.StripeCheckout.v1");
        var cookie = protector.Protect(JsonSerializer.Serialize(new
        {
            SessionId = session,
            Fingerprint = "demo",
            PromotionIds = new[] { sale.Id }
        }));
        Assert.Equal("£14.00", await ProductPriceAsync("stripe_checkout=" + cookie));
        canonical.DefaultRequestHeaders.Add("Cookie", "stripe_checkout=" + cookie);
        await MerchantChecks.VerifyVariantAsync(canonical, anonymous, token);
        canonical.DefaultRequestHeaders.Remove("Cookie");
        accessor.HttpContext = new DefaultHttpContext();
        try
        {
            accessor.HttpContext.Request.Headers.Cookie = "stripe_checkout=" + cookie;
            using var scope = services.CreateScope();
            var shopper = scope.ServiceProvider;
            var retry = await shopper.GetRequiredService<ICheckoutService>().GetCheckoutDetailsAsync(summary, token);
            Assert.Equal(10.50m, retry.SubTotal);
            var cards = await shopper.GetRequiredService<IPromotionService>().GetProductPricesAsync(product, token);
            Assert.All(cards, item => Assert.Equal(14m, item.UnitPrice));
            var withCookie = Assert.Single(await shopper.GetRequiredService<ICatalogueQuoteService>()
                .QuoteAsync([unit], "GB", now, token));
            Assert.Equal(anonymous with { Selection = withCookie.Selection, PriceLine = withCookie.PriceLine }, withCookie);
            Assert.Equal(anonymous.PriceLine.UnitPrice, withCookie.PriceLine.UnitPrice);
            Assert.Equal(anonymous.Available, withCookie.Available);
            Assert.Equal(anonymous.RegularPrice, withCookie.RegularPrice);
        }
        finally
        {
            accessor.HttpContext = null;
        }
        await orders.ReleasePromotionsAsync(session, token);
        Assert.Equal(10.50m, (await QuoteAsync(now)).CurrentPrice);
        options.HistoricalMerchantId = null;
        foreach (var offer in offers)
        {
            await promotions.RemovePromotionAsync(offer.Id, token);
        }

        // A host can make unreviewed stock unavailable without changing its CMS or saved records.
        var policy = Options.Create(new CatalogueOptions().WithDefaultAvailability(ProductAvailability.SoldOut)
            .WithDefaultMerchantListing(true));
        var quotes = ActivatorUtilities.CreateInstance<CatalogueQuoteService>(services, policy);
        var cardsWithPolicy = ActivatorUtilities.CreateInstance<PromotionService>(services, policy);
        var basketWithPolicy = ActivatorUtilities.CreateInstance<BasketService>(services, policy);
        var checkoutWithPolicy = ActivatorUtilities.CreateInstance<CheckoutService>(services, policy);
        var audio = batch[1].Selection.Product;
        var legacy = new CheckoutSummary { CountryCode = "GB", Items = [new() { MerchId = audio.Id }] };
        var reviewed = await quotes.QuoteAsync([legacy.Items[0], unit], "GB", now, token);
        Assert.True(reviewed[0].CanPublish);
        Assert.False(reviewed[0].Available);
        Assert.True(reviewed[1].Available);
        Assert.False(Assert.Single(await cardsWithPolicy.GetProductPricesAsync(audio, token)).CanBuy);
        Assert.Single((await basketWithPolicy.GetDetailsAsync(legacy, token)).UnavailableItems);
        Assert.Single((await checkoutWithPolicy.GetCheckoutDetailsAsync(legacy, token)).UnavailableItems);
        Assert.Single((await checkout.GetCheckoutDetailsAsync(legacy, token)).Items);

        var collection = db.GetCollection<BsonDocument>("merches");
        var filter = new BsonDocument("_id", ObjectId.Parse(print));
        var update = Builders<BsonDocument>.Update;
        await collection.UpdateOneAsync(filter, update.Set("postageprofile", "missing"), cancellationToken: token);
        var missing = await QuoteAsync(now);
        Assert.False(missing.CanPublish);
        Assert.Contains("postage", missing.PublicationIssue);
        Assert.Null(missing.StandardDelivery);
        Assert.Empty(await MerchantChecks.FeedAsync(canonical, token));
        Assert.Null(await checkout.GetCheckoutDetailsAsync(summary, token));
        await collection.UpdateOneAsync(filter, update.Set("postageprofile", "Small parcel")
            .Set("options.1.availability", "SoldOut").Set("options.1.price", "16.75"), cancellationToken: token);
        var sold = await QuoteAsync(now);
        Assert.True(sold.CanPublish);
        await MerchantChecks.VerifyVariantAsync(canonical, sold, token);
        Assert.False(sold.Available);
        Assert.Equal("Sold out", await ProductPriceAsync());
        Assert.Equal(16.75m, sold.CurrentPrice);
        Assert.Single((await checkout.GetCheckoutDetailsAsync(summary, token)).UnavailableItems);
        await collection.UpdateOneAsync(filter, update.Unset("options.1.availability")
            .Unset("options.1.price"), cancellationToken: token);
        await MerchantChecks.VerifyCatalogueAsync(services, db, canonical, token);
    }
}
