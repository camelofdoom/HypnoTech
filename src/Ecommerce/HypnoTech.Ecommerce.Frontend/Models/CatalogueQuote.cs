using System;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;

namespace HypnoTech.Ecommerce.Frontend.Models;

public sealed record CatalogueQuote(
    MerchSelection Selection,
    string MerchantId,
    decimal? CurrentPrice,
    decimal? StandardDelivery,
    DateTimeOffset? SaleStartsAt,
    DateTimeOffset? SaleEndsAt,
    string PublicationIssue)
{
    // Hosts can render the exact one-unit calculation used by a public offer.
    public BasketItemDetails PriceLine { get; init; }
    public string Currency => "GBP";
    public decimal? RegularPrice => Selection?.Price;
    public bool? Available => Selection?.Available;
    public bool CanPublish => PublicationIssue == null;
}
