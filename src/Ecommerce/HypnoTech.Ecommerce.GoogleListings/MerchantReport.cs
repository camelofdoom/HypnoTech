using System;
using System.Collections.Generic;
using System.Linq;
using HypnoTech.Ecommerce.Frontend.Models;

namespace HypnoTech.Ecommerce.GoogleListings;

public sealed record MerchantShipping(MerchantMarket Market, decimal Cost);

public sealed record MerchantOffer(CatalogueQuote Quote, string Title, string Url, string Image,
    string Condition, IReadOnlyList<MerchantShipping> Shipping)
{
    public string Id => Quote.MerchantId;
    public bool OnSale => Quote.CurrentPrice < Quote.RegularPrice;
}

public sealed record MerchantProduct(string Title, string Url, string GroupId,
    IReadOnlyList<string> VariesBy, IReadOnlyList<MerchantOffer> Offers);

public sealed record MerchantIssue(string ProductId, string OptionId, string Reason);

// Compare on permanent source keys so even a change to a historical merchant ID is visible.
public sealed record MerchantSnapshot(string ProductId, string OptionId, string Id, string GroupId,
    decimal Price, decimal CurrentPrice, bool Available, Dictionary<string, decimal> Shipping);

public sealed record MerchantReport(IReadOnlyList<MerchantProduct> Products, IReadOnlyList<MerchantIssue> Issues)
{
    public IEnumerable<MerchantSnapshot> Snapshot() =>
        from product in Products
        from offer in product.Offers
        let quote = offer.Quote
        select new MerchantSnapshot(quote.Selection.Product.Id, quote.Selection.Option?.Id, offer.Id,
            product.GroupId, quote.RegularPrice.Value, quote.CurrentPrice.Value, quote.Available.Value,
            offer.Shipping.ToDictionary(rate => rate.Market.Country, rate => rate.Cost));

    public IEnumerable<MerchantIssue> Compare(IEnumerable<MerchantSnapshot> previous)
    {
        var current = Snapshot().ToDictionary(row => (row.ProductId, row.OptionId));
        foreach (var old in previous)
        {
            MerchantIssue Change(string reason) => new(old.ProductId, old.OptionId, reason);
            if (!current.Remove((old.ProductId, old.OptionId), out var row))
            {
                yield return Change(old.OptionId == null ? "Missing product" : "Missing variant");
                continue;
            }

            if (old.Id != row.Id)
            {
                yield return Change($"Offer ID changed from {old.Id} to {row.Id}");
            }

            if (old.GroupId != row.GroupId)
            {
                yield return Change($"Group ID changed from {old.GroupId} to {row.GroupId}");
            }

            if (old.Price != row.Price || old.CurrentPrice != row.CurrentPrice)
            {
                yield return Change("Regular or current price changed");
            }

            if (old.Available != row.Available)
            {
                yield return Change("Availability changed");
            }

            if (old.Shipping.Count != row.Shipping.Count || old.Shipping.Any(rate =>
                !row.Shipping.TryGetValue(rate.Key, out var amount) || amount != rate.Value))
            {
                yield return Change("Shipping changed");
            }
        }

        foreach (var row in current.Values)
        {
            yield return new(row.ProductId, row.OptionId, "New offer");
        }
    }
}
