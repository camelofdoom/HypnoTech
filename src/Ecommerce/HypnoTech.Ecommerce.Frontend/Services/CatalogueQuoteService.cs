using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.Extensions.Options;

namespace HypnoTech.Ecommerce.Frontend.Services;

public sealed class CatalogueQuoteService(IMerchRepository merch, ICountryRepository countries,
    IPostageProfileRepository postage, IOptions<ECommerceOptions> ecommerce,
    IOptions<CatalogueOptions> options, IPromotionRepository promotions = null) : ICatalogueQuoteService
{
    public async Task<IReadOnlyList<CatalogueQuote>> QuoteAsync(IReadOnlyList<BasketItemSummary> selections,
        string countryCode, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (selections.Count == 0)
        {
            return [];
        }

        return await QuoteProductsAsync(await merch.GetMerchFlattenedAsync(cancellationToken),
            selections, countryCode, at, cancellationToken);
    }

    public async Task<IReadOnlyList<CatalogueQuote>> QuoteProductsAsync(IReadOnlyList<MerchItem> catalogue,
        IReadOnlyList<BasketItemSummary> selections, string countryCode, DateTimeOffset at,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // One fresh snapshot per batch. Never credit a shopper's pending promotion reservation.
        var products = catalogue.ToDictionary(item => item.Id);
        var country = await countries.GetCountryByCodeAsync(countryCode, cancellationToken);
        var rates = (await postage.GetRatesAsync(cancellationToken)).ToDictionary(profile => profile.Name);
        var offers = await CataloguePricing.ReadAsync(ecommerce.Value, promotions, cancellationToken);
        var results = new List<CatalogueQuote>(selections.Count);
        foreach (var unit in selections)
        {
            cancellationToken.ThrowIfCancellationRequested();
            products.TryGetValue(unit?.MerchId ?? "", out var product);
            var selection = MerchSelection.Resolve(options.Value.ApplyDefaults(product), unit?.OptionId);
            if (selection == null)
            {
                results.Add(new(null, null, null, null, null, null, "Unknown product or option."));
                continue;
            }

            var delivery = new CheckoutDetails(false);
            rates.TryGetValue(product.PostageProfile ?? "", out var profile);
            var hasRate = delivery.TryAddPostage(product, profile, country?.Region);
            var (item, cost) = CataloguePricing.Calculate(selection, offers, at,
                hasRate ? (country.Region, delivery.Postage) : null);
            var sale = item.PromotionId == null ? null : offers.First(p => p.Id == item.PromotionId);
            var id = options.Value.HistoricalMerchantId?.Invoke(selection) ?? selection.MerchantId;
            var issue = selection switch
            {
                { Price: null } => "Invalid product price.",
                { Available: null } => "Availability needs review.",
                { Listed: false } => "Merchant listing is excluded or unreviewed.",
                _ when string.IsNullOrWhiteSpace(id) => "Missing merchant identifier.",
                _ when country == null => "Unknown destination.",
                _ when !hasRate => "Missing postage profile or destination rate.",
                _ => null
            };
            results.Add(new(selection, id, selection.Price.HasValue ? item.UnitPrice : null, cost,
                sale?.StartsAt, sale?.EndsAt, issue)
            { PriceLine = item });
        }
        return results;
    }
}
