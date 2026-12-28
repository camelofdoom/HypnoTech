using System;
using HypnoTech.Ecommerce.Models;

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
    public string Currency => "GBP";
    public decimal? RegularPrice => Selection?.Price;
    public bool? Available => Selection?.Available;
    public bool CanPublish => PublicationIssue == null;
}
