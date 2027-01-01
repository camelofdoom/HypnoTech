using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dtos.Requests;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Dal.Retention;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Xunit;

namespace HypnoTech.Persistence.ContractTests.Ecommerce;

public abstract class EcommerceRepositoryProviderContractTests
{
    protected abstract IEnumerable<IEcommerceRepositoryContractContext> CreateContractContexts();

    [Fact]
    public async Task Catalogue_groups_and_orders_items_and_supports_slug_lookup()
    {
        await ForEachContextAsync(async context =>
        {
            await SeedCatalogueAsync(context, includeVariant: true);

            var flattened = await context.MerchRepository.GetMerchFlattenedAsync(
                TestContext.Current.CancellationToken);
            var grouped = await context.MerchRepository.GetMerchAsync(
                TestContext.Current.CancellationToken);
            var audio = await context.MerchRepository.GetMerchItemAsync(
                "synthetic-audio",
                TestContext.Current.CancellationToken);

            Assert.Equal(["Synthetic print", "Synthetic audio"], flattened.Select(item => item.Name));
            Assert.Equal("Synthetic print", grouped.Single().SubCategories.First().Items.Single().Name);
            Assert.Equal("Synthetic audio", audio.Name);
            Assert.Null(audio.Availability);
            var print = flattened.First();
            Assert.Equal("InStock", print.Availability);
            Assert.Equal("Include", print.MerchantListing);
            Assert.Equal("0012345678905", print.Gtin);
            var option = Assert.Single(print.Options);
            Assert.Equal("64b710000000000000000002", option.Id);
            Assert.Equal("variant", option.Sku);
            Assert.Equal("SoldOut", option.Availability);
            Assert.Equal("16.00", option.Price);
            Assert.Equal("/example.png", option.ImagePath);
        });
    }

    [Fact]
    public async Task Promotions_preserve_independent_selections_and_replace_them_when_edited()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            var repository = context.PromotionRepository;
            Assert.Empty(await repository.GetPromotionsAsync(token));
            var offer = new Promotion
            {
                Name = "Print and audio",
                Type = PromotionType.BuyXGetY,
                Enabled = true,
                Code = "  PRINT  ",
                StartsAt = new DateTimeOffset(2027, 6, 1, 9, 0, 0, TimeSpan.FromHours(1)),
                EndsAt = new DateTimeOffset(2027, 6, 8, 9, 0, 0, TimeSpan.Zero),
                QualifyingProducts = [new() { Category = "Shop", SubCategory = "Prints" }, new() { FormatId = "vinyl" }],
                RewardProducts = [new() { MerchId = "print", OptionId = "blue" }],
                RequiredQuantity = 2,
                RewardQuantity = 3,
                MinimumSpend = 24.75m,
                DiscountType = DiscountType.FixedAmount,
                DiscountAmount = 3.25m,
                MaximumUsesPerOrder = 2,
                MaximumTotalUses = 12
            };
            Assert.Null(await repository.SavePromotionAsync(offer, token));

            var saved = Assert.Single(await repository.GetPromotionsAsync(token));
            Assert.False(string.IsNullOrEmpty(saved.Id));
            Assert.Equal(offer.Name, saved.Name);
            Assert.Equal(PromotionType.BuyXGetY, saved.Type);
            Assert.True(saved.Enabled);
            Assert.Equal("PRINT", saved.Code);
            Assert.Equal(new DateTimeOffset(2027, 6, 1, 8, 0, 0, TimeSpan.Zero), saved.StartsAt);
            Assert.Equal(offer.EndsAt, saved.EndsAt);
            Assert.Equal(2, saved.QualifyingProducts.Count);
            var category = saved.QualifyingProducts.Single(s => s.Category == "Shop");
            Assert.Equal("Prints", category.SubCategory);
            Assert.Contains(saved.QualifyingProducts, s => s.FormatId == "vinyl");
            var reward = Assert.Single(saved.RewardProducts);
            Assert.Equal("print", reward.MerchId);
            Assert.Equal("blue", reward.OptionId);
            Assert.Equal(2, saved.RequiredQuantity);
            Assert.Equal(3, saved.RewardQuantity);
            Assert.Equal(24.75m, saved.MinimumSpend);
            Assert.Equal(DiscountType.FixedAmount, saved.DiscountType);
            Assert.Equal(3.25m, saved.DiscountAmount);
            Assert.Equal(2, saved.MaximumUsesPerOrder);
            Assert.Equal(12, saved.MaximumTotalUses);

            saved.Enabled = false;
            saved.Type = PromotionType.Sale;
            saved.QualifyingProducts = [new() { WholeShop = true }];
            saved.RewardProducts.Clear();
            saved.Code = " ";
            saved.StartsAt = saved.EndsAt = null;
            Assert.Null(await repository.SavePromotionAsync(saved, token));
            var edited = Assert.Single(await repository.GetPromotionsAsync(token));
            Assert.Equal(saved.Id, edited.Id);
            Assert.False(edited.Enabled);
            Assert.Equal(PromotionType.Sale, edited.Type);
            Assert.True(Assert.Single(edited.QualifyingProducts).WholeShop);
            Assert.Empty(edited.RewardProducts);
            Assert.Null(edited.Code);
            Assert.Null(edited.StartsAt);
            Assert.Null(edited.EndsAt);

            await repository.RemovePromotionAsync(saved.Id, token);
            Assert.Empty(await repository.GetPromotionsAsync(token));
        });
    }

    [Fact]
    public async Task Stored_promotions_feed_the_best_saving_calculation()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            var repository = context.PromotionRepository;
            var start = new DateTimeOffset(2027, 6, 1, 9, 0, 0, TimeSpan.Zero);
            var sale = new Promotion
            {
                Name = "Prints sale",
                Enabled = true,
                StartsAt = start,
                QualifyingProducts = [new() { Category = "Shop", SubCategory = "Prints" }],
                DiscountAmount = 20
            };
            var code = new Promotion
            {
                Name = "Members",
                Enabled = true,
                Type = PromotionType.MoneyOff,
                Code = "SAVE5",
                QualifyingProducts = [new() { WholeShop = true }],
                DiscountType = DiscountType.FixedAmount,
                DiscountAmount = 5m
            };
            Assert.Null(await repository.SavePromotionAsync(sale, token));
            Assert.Null(await repository.SavePromotionAsync(code, token));
            var offers = await repository.GetPromotionsAsync(token);
            var basket = new BasketSummary { Items = [new() { MerchId = "print" }] };
            MerchItem[] catalogue = [new() { Id = "print", Category = "Shop", SubCategory = "Prints", Price = "15.00" }];

            var prices = new BasketPricing(basket, catalogue);
            Assert.Equal(15m, prices.Calculate(offers, start.AddMinutes(-1)).SubTotal);
            Assert.Equal(12m, prices.Calculate(offers, start).SubTotal);
            basket.PromotionCode = "save5";
            var discounted = new BasketPricing(basket, catalogue).Calculate(offers, start);
            Assert.Equal(10m, discounted.SubTotal);
            Assert.Equal(code.Id, Assert.Single(discounted.Items).PromotionId);
        });
    }

    [Fact]
    public async Task A_preview_prices_the_draft_in_place_of_its_saved_offer_without_writing_or_reserving()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            await SeedCatalogueAsync(context);
            var merch = context.MerchRepository;
            var print = await merch.GetMerchItemAsync("synthetic-print", token);
            var repository = context.PromotionRepository;
            var offer = LimitedOffer("Prints");
            offer.DiscountAmount = 50m;
            Assert.Null(await repository.SavePromotionAsync(offer, token));
            var sale = new Promotion
            {
                Name = "Weekend",
                Enabled = true,
                DiscountAmount = 10m,
                QualifyingProducts = [new() { WholeShop = true }]
            };
            Assert.Null(await repository.SavePromotionAsync(sale, token));
            var draft = new Promotion
            {
                Id = offer.Id,
                Name = "Draft",
                Code = "PRINT",
                DiscountAmount = 25m,
                StartsAt = DateTimeOffset.UtcNow.AddDays(1),
                MaximumTotalUses = 1,
                QualifyingProducts = [new() { MerchId = print.Id }]
            };
            List<BasketItemSummary> items = [new() { MerchId = print.Id }];
            var preview = await repository.PreviewAsync(merch, draft, items, token);
            Assert.Null(preview.Error);
            Assert.False(draft.Enabled);
            Assert.NotNull(draft.StartsAt);
            Assert.Equal(10.50m, preview.Basket.SubTotal);
            Assert.Equal("PRINT", preview.Basket.AppliedPromotionCode);
            var stored = (await repository.GetPromotionsAsync(token)).Single(p => p.Id == offer.Id);
            Assert.Equal("Prints", stored.Name);
            Assert.Equal(50m, stored.DiscountAmount);
            Assert.Equal(1, stored.RemainingUses);

            draft.DiscountAmount = 5m;
            var cheaper = await repository.PreviewAsync(merch, draft, items, token);
            Assert.Equal(12.60m, cheaper.Basket.SubTotal);
            Assert.Contains("automatic", cheaper.Basket.PromotionCodeMessage);
            var orders = Assert.IsAssignableFrom<IPromotionOrderRepository>(context.OrderRepository);
            Assert.True(await orders.TryReservePromotionsAsync("other-checkout", [offer.Id], token));
            draft.DiscountAmount = 25m;
            var held = await repository.PreviewAsync(merch, draft, items, token);
            Assert.Contains("reserved", held.Basket.PromotionCodeMessage);
            Assert.Equal(12.60m, held.Basket.SubTotal);
            Assert.Equal(1, (await repository.GetPromotionsAsync(token)).Single(p => p.Id == offer.Id).ReservedUses);

            var missing = await repository.PreviewAsync(merch, draft, [new() { MerchId = "gone" }], token);
            Assert.NotNull(missing.Error);
            Assert.Null(missing.Basket);
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                repository.PreviewAsync(merch, draft, items, cancelled.Token));
        });
    }

    [Fact]
    public async Task Promotions_reject_invalid_rules_before_writing()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            var repository = context.PromotionRepository;
            var offer = new Promotion { Name = "Weekend", DiscountAmount = 20 };
            Assert.NotNull(await repository.SavePromotionAsync(offer, token));
            offer.QualifyingProducts.Add(new() { WholeShop = true });
            offer.DiscountAmount = 101;
            Assert.NotNull(await repository.SavePromotionAsync(offer, token));
            offer.DiscountAmount = 50;
            offer.StartsAt = offer.EndsAt = DateTimeOffset.UtcNow;
            Assert.NotNull(await repository.SavePromotionAsync(offer, token));
            offer.EndsAt = null;
            offer.Type = PromotionType.BuyXGetY;
            Assert.NotNull(await repository.SavePromotionAsync(offer, token));
            offer.RewardProducts.Add(new() { WholeShop = true });
            offer.MaximumUsesPerOrder = 0;
            Assert.NotNull(await repository.SavePromotionAsync(offer, token));
            Assert.Empty(await repository.GetPromotionsAsync(token));
        });
    }

    [Fact]
    public async Task Postage_profiles_preserve_values_and_protect_profiles_used_by_merch()
    {
        await ForEachContextAsync(async context =>
        {
            await SeedCatalogueAsync(context);
            var usedProfile = CreatePostageProfile("Used profile", 3.50m);
            var unusedProfile = CreatePostageProfile("Unused profile", 1.25m);
            await context.PostageProfileRepository.AddProfileAsync(
                usedProfile,
                TestContext.Current.CancellationToken);
            await context.PostageProfileRepository.AddProfileAsync(
                unusedProfile,
                TestContext.Current.CancellationToken);

            var profiles = await context.PostageProfileRepository.GetProfilesAsync(
                TestContext.Current.CancellationToken);
            Assert.False(profiles.Single(profile => profile.Name == "Used profile").CanDelete);
            Assert.True(profiles.Single(profile => profile.Name == "Unused profile").CanDelete);
            Assert.Contains(
                "cannot be removed",
                await context.PostageProfileRepository.RemoveProfileAsync(
                    usedProfile.Id,
                    TestContext.Current.CancellationToken));
            Assert.Null(await context.PostageProfileRepository.RemoveProfileAsync(
                unusedProfile.Id,
                TestContext.Current.CancellationToken));

            usedProfile.UnitedKingdom = new PostageRegion { Alone = 4.25m, WithOthers = 1.50m, TrackingSurcharge = 3.75m };
            await context.PostageProfileRepository.UpdateProfileAsync(
                usedProfile,
                TestContext.Current.CancellationToken);
            var updated = await context.PostageProfileRepository.GetProfileAsync(
                "Used profile", TestContext.Current.CancellationToken);
            Assert.Equal(4.25m, updated.UnitedKingdom.Alone);
            Assert.Equal(3.75m, updated.UnitedKingdom.TrackingSurcharge);
            Assert.Null(updated.EuropeanUnion.TrackingSurcharge);

            updated.UnitedKingdom.TrackingSurcharge = null;
            await context.PostageProfileRepository.UpdateProfileAsync(updated, TestContext.Current.CancellationToken);
            Assert.Null((await context.PostageProfileRepository.GetProfileForEditAsync(
                updated.Id, TestContext.Current.CancellationToken)).UnitedKingdom.TrackingSurcharge);
        });
    }

    [Fact]
    public async Task Orders_preserve_lifecycle_country_enrichment_and_paging()
    {
        await ForEachContextAsync(async context =>
        {
            await context.SeedCountriesAsync(
            [
                new Country
                {
                    Code = "GB",
                    DisplayText = "United Kingdom",
                    Region = "UK"
                }
            ], TestContext.Current.CancellationToken);

            var completedOrder = CreateOrder("PAY-COMPLETE");
            completedOrder.Tracked = true;
            completedOrder.Postage = 8m;
            completedOrder.TrackingSurcharge = 3.75m;
            await context.OrderRepository.SaveOrderAsync(
                completedOrder,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                "United Kingdom",
                (await context.OrderRepository.GetOrderAsync(
                    completedOrder.PaymentId,
                    TestContext.Current.CancellationToken)).Address.Country);

            Assert.Empty((await context.OrderRepository.GetOrdersAsync(
                new PagedRequest { Page = 1, PageSize = 10 },
                TestContext.Current.CancellationToken)).Items);

            var completed = await context.OrderRepository.CompleteOrderAsync(
                new PaymentCompletion
                {
                    PaymentId = completedOrder.PaymentId,
                    PayerId = "synthetic-payer",
                    SaleId = "synthetic-sale",
                    SaleUrl = "https://example.test/sale/synthetic-sale",
                    EmailAddress = "buyer@example.test"
                },
                TestContext.Current.CancellationToken);
            Assert.Equal("COMPLETE", completed.Status);
            Assert.True(completed.Tracked);
            Assert.Equal(8m, completed.Postage);
            Assert.Equal(3.75m, completed.SpecialDeliveryCost);
            Assert.Single((await context.OrderRepository.GetOrdersAsync(
                new PagedRequest { Page = 1, PageSize = 10 },
                TestContext.Current.CancellationToken)).Items);
            Assert.Equal(
                "SHIPPED",
                (await context.OrderRepository.MarkAsShippedAsync(
                    completedOrder.PaymentId,
                    TestContext.Current.CancellationToken)).Status);

            var cancelledOrder = CreateOrder("PAY-CANCELLED");
            await context.OrderRepository.SaveOrderAsync(
                cancelledOrder,
                TestContext.Current.CancellationToken);
            await context.OrderRepository.CancelOrderAsync(
                cancelledOrder.PaymentId,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                "CANCELLED",
                (await context.OrderRepository.GetOrderAsync(
                    cancelledOrder.PaymentId,
                    TestContext.Current.CancellationToken)).Status);
        });
    }

    [Fact]
    public async Task Order_lines_keep_the_charged_unit_discount_and_code_after_the_offer_is_removed()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            await context.SeedCountriesAsync(
                [new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            var promotion = new Promotion
            {
                Enabled = true,
                Name = "Subscribers",
                Code = "THANKS",
                DiscountAmount = 25m,
                Type = PromotionType.MoneyOff,
                QualifyingProducts = [new() { WholeShop = true }]
            };
            Assert.Null(await context.PromotionRepository.SavePromotionAsync(promotion, token));
            var order = CreateOrder("PAY-OFFER");
            order.Items =
            [
                new() { Item = "Print", Quantity = 2, RowPrice = 10.50m, UnitDiscount = 3.50m,
                    PromotionCode = promotion.Code, PromotionId = promotion.Id, PromotionName = promotion.Name },
                new() { Item = "Tape", Quantity = 1, RowPrice = 6m }
            ];
            await context.OrderRepository.SaveOrderAsync(order, token);
            await context.PromotionRepository.RemovePromotionAsync(promotion.Id, token);
            var saved = await context.OrderRepository.GetOrderAsync(order.PaymentId, token);
            Assert.Equal(7m, saved.Discount);
            Assert.Equal("THANKS", saved.PromotionCode);
            var print = Assert.Single(saved.Items, i => i.Item == "Print");
            Assert.Equal(promotion.Id, print.PromotionId);
            Assert.Equal("Subscribers", print.PromotionName);
            Assert.Equal(14m, print.OriginalUnitPrice);
            Assert.Equal(10.50m, print.RowPrice);
            var tape = Assert.Single(saved.Items, i => i.Item == "Tape");
            Assert.Null(tape.PromotionCode);
            Assert.Null(tape.UnitDiscount);
            Assert.Equal(6m, tape.OriginalUnitPrice);
        });
    }

    [Fact]
    public async Task Free_delivery_saves_the_threshold_and_preserves_the_saving_after_removal()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            var offer = new Promotion
            {
                Name = "Postage offer",
                Code = "FREE",
                Type = PromotionType.FreeDelivery,
                Enabled = true,
                MinimumSpend = -1m,
                MaximumTotalUses = 1
            };
            var promotions = context.PromotionRepository;
            Assert.NotNull(await promotions.SavePromotionAsync(offer, token));
            offer.MinimumSpend = 20.50m;
            Assert.Null(await promotions.SavePromotionAsync(offer, token));
            var stored = Assert.Single(await promotions.GetPromotionsAsync(token));
            Assert.Equal(PromotionType.FreeDelivery, stored.Type);
            Assert.Equal(20.50m, stored.MinimumSpend);
            Assert.Null(stored.MaximumUsesPerOrder);
            Assert.Empty(stored.QualifyingProducts);

            await context.SeedCountriesAsync(
                [new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            var order = CreateOrder("PAY-DELIVERY");
            order.DeliveryDiscount = new DeliveryDiscount
            {
                PromotionId = stored.Id,
                PromotionCode = stored.Code,
                PromotionName = stored.Name,
                Amount = 4.50m
            };
            await context.OrderRepository.SaveOrderAsync(order, token);
            await promotions.RemovePromotionAsync(offer.Id, token);
            var saved = await context.OrderRepository.GetOrderAsync(order.PaymentId, token);
            Assert.Equal("FREE", saved.PromotionCode);
            Assert.Equal(4.50m, saved.DeliveryDiscount.Amount);
            Assert.Equal(offer.Id, saved.DeliveryDiscount.PromotionId);
            Assert.Equal(offer.Name, saved.DeliveryDiscount.PromotionName);
        });
    }

    private static Promotion LimitedOffer(string name) => new()
    {
        Name = name,
        Enabled = true,
        MaximumTotalUses = 1,
        DiscountAmount = 20m,
        QualifyingProducts = [new() { WholeShop = true }]
    };

    [Fact]
    public async Task Only_one_checkout_can_reserve_the_last_use_and_only_payment_consumes_it()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            var promotions = context.PromotionRepository;
            var orders = Assert.IsAssignableFrom<IPromotionOrderRepository>(context.OrderRepository);
            await context.SeedCountriesAsync(
                [new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            var offer = LimitedOffer("One use");
            Assert.Null(await promotions.SavePromotionAsync(offer, token));
            var buyers = new[] { "first", "second" };
            var results = await Task.WhenAll(buyers.Select(id =>
                orders.TryReservePromotionsAsync(id, [offer.Id, offer.Id], token)));
            var winner = Assert.Single(buyers.Where((_, i) => results[i]));
            var order = CreateOrder("cs_test_last");
            order.PromotionReservationId = winner;
            await orders.SaveOrderAsync(order, token);
            offer.Name = "Edited during checkout";
            Assert.Null(await promotions.SavePromotionAsync(offer, token));
            var pending = Assert.Single(await promotions.GetPromotionsAsync(token));
            Assert.Equal(1, pending.ReservedUses);
            Assert.Equal(0, pending.RedeemedUses);
            Assert.Equal(0, pending.RemainingUses);

            var cancellations = await Task.WhenAll(orders.TryCancelOrderAsync(order.PaymentId, token),
                orders.TryCancelOrderAsync(order.PaymentId, token));
            Assert.Single(cancellations.Where(changed => changed));
            await orders.CancelOrderAsync(order.PaymentId, token);
            Assert.Equal(1, Assert.Single(await promotions.GetPromotionsAsync(token)).RemainingUses);
            Assert.True(await orders.TryReservePromotionsAsync("next", [offer.Id], token));
            var paid = CreateOrder("cs_test_paid");
            paid.PromotionReservationId = "next";
            await orders.SaveOrderAsync(paid, token);
            var callback = new PaymentCompletion { PaymentId = paid.PaymentId, SaleId = "pi_test" };
            var completed = await Task.WhenAll(orders.CompleteOrderAsync(callback, token),
                orders.CompleteOrderAsync(callback, token));
            Assert.Single(completed.Where(result => result != null));
            Assert.False(await orders.TryCancelOrderAsync(paid.PaymentId, token));
            await orders.ReleasePromotionsAsync("next", token);
            Assert.False(await orders.TryReservePromotionsAsync("extra", [offer.Id], token));
            Assert.Null(await promotions.SavePromotionAsync(offer, token));
            var used = Assert.Single(await promotions.GetPromotionsAsync(token));
            Assert.Equal(0, used.ReservedUses);
            Assert.Equal(1, used.RedeemedUses);
            Assert.Equal(0, used.RemainingUses);
        });
    }

    [Fact]
    public async Task A_failed_reservation_releases_other_offers_and_paypal_execution_excludes_cancellation()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            var promotions = context.PromotionRepository;
            var orders = Assert.IsAssignableFrom<IPromotionOrderRepository>(context.OrderRepository);
            await context.SeedCountriesAsync(
                [new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            Assert.Null(await promotions.SavePromotionAsync(LimitedOffer("Offer one"), token));
            Assert.Null(await promotions.SavePromotionAsync(LimitedOffer("Offer two"), token));
            var ids = (await promotions.GetPromotionsAsync(token)).Select(p => p.Id).Order(StringComparer.Ordinal).ToArray();
            Assert.True(await orders.TryReservePromotionsAsync("existing", [ids[1]], token));
            Assert.False(await orders.TryReservePromotionsAsync("both", ids, token));
            Assert.True(await orders.TryReservePromotionsAsync("retry", [ids[0]], token));
            await orders.ReleasePromotionsAsync("existing", token);
            await orders.ReleasePromotionsAsync("retry", token);
            Assert.True(await orders.TryReservePromotionsAsync("paypal", ids, token));
            var order = CreateOrder("PAY-LIMITED");
            order.PromotionReservationId = "paypal";
            await orders.SaveOrderAsync(order, token);
            Assert.True(await orders.TryBeginPayPalExecutionAsync(order.PaymentId, token));
            Assert.False(await orders.TryBeginPayPalExecutionAsync(order.PaymentId, token));
            await orders.CancelOrderAsync(order.PaymentId, token);
            Assert.False(await orders.TryReservePromotionsAsync("too-late", ids, token));
            Assert.NotNull(await orders.CompleteOrderAsync(new PaymentCompletion { PaymentId = order.PaymentId }, token));
            Assert.All(await promotions.GetPromotionsAsync(token), p => Assert.Equal(1, p.RedeemedUses));

            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                orders.TryReservePromotionsAsync("cancelled", ids, cancelled.Token));
        });
    }

    [Fact]
    public async Task Only_one_payment_callback_can_complete_a_created_order()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            await context.SeedCountriesAsync(
                [new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            var repository = context.OrderRepository;
            var order = CreateOrder("cs_test_checkout");
            order.MailingListConsent = "consent-version";
            order.Items.Add(new OrderItem { Item = "Print", Quantity = 2, RowPrice = 14m });
            await repository.SaveOrderAsync(order, token);
            Assert.Equal(order.MailingListConsent, (await repository.GetOrderAsync(order.PaymentId, token)).MailingListConsent);
            var completion = new PaymentCompletion { PaymentId = order.PaymentId, SaleId = "pi_test" };
            var results = await Task.WhenAll(repository.CompleteOrderAsync(completion, token),
                repository.CompleteOrderAsync(completion, token));
            var completed = Assert.Single(results.Where(item => item != null));
            Assert.Equal("COMPLETE", completed.Status);
            Assert.Null(completed.MailingListConsent);
            Assert.Equal("Print", Assert.Single(completed.Items).Item);
            await repository.CancelOrderAsync(order.PaymentId, token);
            Assert.Equal("COMPLETE", (await repository.GetOrderAsync(order.PaymentId, token)).Status);
            await repository.MarkAsShippedAsync(order.PaymentId, token);
            Assert.Null(await repository.CompleteOrderAsync(completion, token));
            Assert.Equal("SHIPPED", (await repository.GetOrderAsync(order.PaymentId, token)).Status);

            var expired = CreateOrder("cs_test_expired");
            expired.MailingListConsent = "consent-version";
            await repository.SaveOrderAsync(expired, token);
            await repository.CancelOrderAsync(expired.PaymentId, token);
            Assert.Null((await repository.GetOrderAsync(expired.PaymentId, token)).MailingListConsent);
            Assert.Null(await repository.CompleteOrderAsync(
                new PaymentCompletion { PaymentId = expired.PaymentId }, token));
        });
    }

    [Fact]
    public async Task Download_codes_are_assigned_once_and_report_exhausted_collections()
    {
        await ForEachContextAsync(async context =>
        {
            var collection = new DownloadCodeCollection
            {
                Name = "Synthetic album",
                RedemptionUrl = "https://example.test/redeem",
                Codes =
                [
                    new DownloadCode { Code = "SYNTHETIC-ONE" },
                    new DownloadCode { Code = "SYNTHETIC-TWO" }
                ]
            };
            await context.DownloadCodeRepository.AddCodeCollectionAsync(
                collection,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                "SYNTHETIC-ONE",
                await context.DownloadCodeRepository.AssignDownloadCodeAsync(
                    collection.Id,
                    "first@example.test",
                    TestContext.Current.CancellationToken));

            var assignment = await context.DownloadCodeRepository.AssignDownloadCodesAsync(
                new Order
                {
                    EmailAddress = "second@example.test",
                    DownloadCodeIds = [collection.Id, collection.Id]
                },
                TestContext.Current.CancellationToken);
            Assert.Equal("SYNTHETIC-TWO", Assert.Single(assignment.AssignedDownloadCodes).Code);
            Assert.Equal("Synthetic album", Assert.Single(assignment.ExpiredCollections));
        });
    }

    [Fact]
    public async Task Ecommerce_queries_honour_an_already_cancelled_token()
    {
        await ForEachContextAsync(async context =>
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                context.MerchCategoryTypeRepository.GetTypesAsync(cancelled.Token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                context.PromotionRepository.GetPromotionsAsync(cancelled.Token));
        });
    }

    private sealed class RetentionClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Retention_previews_honour_holds_and_preserve_sales_and_issued_codes()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            await context.SeedCountriesAsync([new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            var clock = new RetentionClock();
            var options = new OrderRetentionOptions { Clock = clock, BatchSize = 1 };
            var orders = context.OrdersWith(options);
            var codes = context.CodesWith(options);
            var preview = new OrderRetentionService(context.Retention, options);
            var service = new OrderRetentionService(context.Retention, options with { EnableWritesAfterPreview = true });
            var collection = new DownloadCodeCollection
            {
                Name = "Print",
                Codes = [new() { Code = "A" }, new() { Code = "B" },
                    new() { Code = "C", AssignedTo = "legacy@example.test" }]
            };
            await codes.AddCodeCollectionAsync(collection, token);
            await codes.AssignDownloadCodeAsync(collection.Id, "manual@example.test", token);
            var order = CreateOrder("cs_test_paid");
            order.DownloadCodeIds = [collection.Id];
            order.Address.Name = "Example";
            order.Items.Add(new OrderItem { Item = "Print", Quantity = 1, RowPrice = 12 });
            order.SubTotal = 12;
            order.Postage = 3;
            order.Total = 15;
            await orders.SaveOrderAsync(order, token);
            var paid = await orders.CompleteOrderAsync(new PaymentCompletion
            {
                PaymentId = order.PaymentId,
                PayerId = "payer",
                SaleId = "sale",
                EmailAddress = "buyer@example.test",
                SaleUrl = "https://example.test/"
            }, token);
            await codes.AssignDownloadCodesAsync(paid, token);
            var shipped = await orders.MarkAsShippedAsync(order.PaymentId, token);
            Assert.Equal(clock.Now.UtcDateTime, shipped.ShippedAtUtc);
            clock.Now = clock.Now.AddMonths(12).AddSeconds(-1);
            Assert.Equal(0, (await preview.PreviewAsync(token)).OrdersRedacted);
            Assert.Null(await orders.MarkAsShippedAsync(order.PaymentId, token));
            clock.Now = clock.Now.AddSeconds(1);
            var expected = await preview.PreviewAsync(token);
            Assert.True(expected.Preview);
            Assert.Equal(1, expected.UnknownDate);
            Assert.Equal(1, expected.OrdersRedacted);
            Assert.Equal(2, expected.RecipientsCleared);
            Assert.Equal("Example", (await orders.GetOrderAsync(order.PaymentId, token)).Address.Name);
            await Assert.ThrowsAsync<InvalidOperationException>(() => preview.ApplyAsync(token));

            Assert.True(await service.SetHoldAsync(order.PaymentId, true, token));
            Assert.False(await context.Retention.RedactAsync(shipped, clock.Now.UtcDateTime, token));
            var held = await service.ApplyAsync(token);
            Assert.Equal(1, held.Held);
            Assert.Equal(1, held.RecipientsCleared);
            Assert.Contains((await codes.GetDownloadCodeCollectionAsync(collection.Id, token)).Codes,
                c => c.AssignedTo == "buyer@example.test");
            Assert.True(await service.SetHoldAsync(order.PaymentId, false, token));
            var result = await service.ApplyAsync(token);
            Assert.Equal(0, result.Errors);
            Assert.Equal(1, result.OrdersRedacted);
            Assert.Equal(1, result.RecipientsCleared);
            var sale = await orders.GetOrderAsync(order.PaymentId, token);
            Assert.Null(sale.Address);
            Assert.Null(sale.EmailAddress);
            Assert.Null(sale.SaleUrl);
            Assert.Null(sale.PayerId);
            Assert.Null(sale.SaleId);
            Assert.Null(sale.DownloadCodeIds);
            Assert.Equal(15, sale.Total);
            Assert.Equal(3, sale.Postage);
            Assert.Equal(12, Assert.Single(sale.Items).RowPrice);
            var issued = await codes.GetDownloadCodeCollectionAsync(collection.Id, token);
            Assert.Equal(3, issued.AssignedCodes);
            Assert.Equal(2, issued.Codes.Count(c => c.AssignedTo == DownloadCode.RemovedRecipient));
            Assert.Empty(await context.DownloadCodeRepository.AssignDownloadCodeAsync(collection.Id, "new@example.test", token));
            var repeated = await service.ApplyAsync(token);
            Assert.Equal(0, repeated.RecipientsCleared + repeated.OrdersRedacted + repeated.SalesDeleted + repeated.Errors);
            var disposal = new OrderRetentionService(context.Retention, options with
            {
                EnableWritesAfterPreview = true,
                AccountingDeadlineUtc = saleDate => saleDate.AddYears(7)
            });
            Assert.Equal(0, (await disposal.ApplyAsync(token)).SalesDeleted);
            clock.Now = clock.Now.AddYears(7);
            Assert.Equal(1, (await disposal.ApplyAsync(token)).SalesDeleted);
            Assert.Null(await orders.GetOrderAsync(order.PaymentId, token));
        });
    }

    [Fact]
    public async Task Only_verified_unpaid_cancellations_expire_and_legacy_dates_are_never_guessed()
    {
        await ForEachContextAsync(async context =>
        {
            var token = TestContext.Current.CancellationToken;
            await context.SeedCountriesAsync([new Country { Code = "GB", DisplayText = "United Kingdom", Region = "UK" }], token);
            var clock = new RetentionClock();
            var options = new OrderRetentionOptions { Clock = clock, BatchSize = 2, EnableWritesAfterPreview = true };
            var orders = context.OrdersWith(options);
            var service = new OrderRetentionService(context.Retention, options);
            foreach (var id in new[] { "cs_expired", "cs_paid", "cs_open", "legacy", "cs_unverified", "PAY-unpaid" })
            {
                await orders.SaveOrderAsync(CreateOrder(id), token);
            }

            await orders.CompleteOrderAsync(new PaymentCompletion { PaymentId = "cs_paid" }, token);
            await orders.CancelOrderAsync("cs_unverified", token);
            await orders.CancelOrderAsync("PAY-unpaid", token);
            await context.OrderRepository.CompleteOrderAsync(new PaymentCompletion { PaymentId = "legacy" }, token);
            await context.OrderRepository.MarkAsShippedAsync("legacy", token);
            var verified = Assert.IsAssignableFrom<IVerifiedCancellationRepository>(orders);
            var offer = LimitedOffer("Scheduled");
            Assert.Null(await context.PromotionRepository.SavePromotionAsync(offer, token));
            var reservations = Assert.IsAssignableFrom<IPromotionOrderRepository>(orders);
            Assert.True(await reservations.TryReservePromotionsAsync("reserved", [offer.Id], token));
            var unsettled = CreateOrder("cs_unsettled");
            unsettled.PromotionReservationId = "reserved";
            unsettled.Status = "CANCELLED";
            unsettled.CancelledAtUtc = clock.Now.UtcDateTime;
            await orders.SaveOrderAsync(unsettled, token);
            Assert.True(await verified.TryCancelVerifiedAsync("cs_expired", token));
            clock.Now = clock.Now.AddDays(30).AddSeconds(-1);
            Assert.False(await verified.TryCancelVerifiedAsync("cs_expired", token));
            Assert.Equal(0, (await service.ApplyAsync(token)).CancelledOrdersDeleted);
            clock.Now = clock.Now.AddSeconds(1);
            var preview = await service.PreviewAsync(token);
            Assert.Equal(3, preview.UnknownDate);
            Assert.Equal(3, preview.NeedsReview);
            Assert.Equal(1, preview.CancelledOrdersDeleted);
            Assert.NotNull(await orders.GetOrderAsync("cs_expired", token));
            Assert.Equal(1, (await service.ApplyAsync(token)).CancelledOrdersDeleted);
            Assert.Null(await orders.GetOrderAsync("cs_expired", token));
            Assert.NotNull(await orders.GetOrderAsync("cs_unsettled", token));
            await reservations.ReleasePromotionsAsync("reserved", token);
            Assert.Equal(1, (await service.ApplyAsync(token)).CancelledOrdersDeleted);
            Assert.Equal(0, (await service.ApplyAsync(token)).CancelledOrdersDeleted);
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ApplyAsync(cancelled.Token));
        });
    }

    private async Task ForEachContextAsync(Func<IEcommerceRepositoryContractContext, Task> assertion)
    {
        foreach (var context in CreateContractContexts())
        {
            await using (context)
            {
                try
                {
                    await assertion(context);
                }
                catch (Exception exception)
                {
                    throw new Xunit.Sdk.XunitException(
                        $"Persistence provider '{context.ProviderName}' failed: {exception}");
                }
            }
        }
    }

    private static async Task SeedCatalogueAsync(IEcommerceRepositoryContractContext context, bool includeVariant = false)
    {
        await context.SeedMerchCategoryTypesAsync(
        [
            new MerchCategoryType
            {
                Name = "Shop",
                Order = 1,
                SubcategoryTypes =
                [
                    new MerchSubcategoryType { Name = "Prints", Order = 1 },
                    new MerchSubcategoryType { Name = "Audio", Order = 2 }
                ]
            }
        ], TestContext.Current.CancellationToken);
        await context.SeedMerchItemsAsync(
        [
            new MerchItem
            {
                Name = "Synthetic audio",
                Category = "Shop",
                SubCategory = "Audio",
                Price = "6.50",
                PostageProfile = "Used profile",
                Slug = "synthetic-audio",
                Options = []
            },
            new MerchItem
            {
                Name = "Synthetic print",
                Category = "Shop",
                SubCategory = "Prints",
                Price = "14.00",
                PostageProfile = "Used profile",
                Slug = "synthetic-print",
                Gtin = "0012345678905",
                MerchantListing = "Include",
                Availability = "InStock",
                Options = includeVariant ? [new() { Id = "64b710000000000000000002", Sku = "variant",
                    Price = "16.00", ImagePath = "/example.png", Availability = "SoldOut" }] : []
            }
        ], TestContext.Current.CancellationToken);
    }

    private static PostageProfile CreatePostageProfile(string name, decimal alone)
    {
        return new PostageProfile
        {
            Name = name,
            UnitedKingdom = new PostageRegion { Alone = alone, WithOthers = 1m },
            EuropeanUnion = new PostageRegion { Alone = alone, WithOthers = 1m },
            RestOfWorld1 = new PostageRegion { Alone = alone, WithOthers = 1m },
            RestOfWorld2 = new PostageRegion { Alone = alone, WithOthers = 1m },
            RestOfWorld3 = new PostageRegion { Alone = alone, WithOthers = 1m }
        };
    }

    private static Order CreateOrder(string paymentId)
    {
        return new Order
        {
            DateTime = new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc),
            PaymentId = paymentId,
            Status = "CREATED",
            Address = new PostageAddress { CountryCode = "GB" },
            Items = [],
            DownloadCodeIds = []
        };
    }
}
