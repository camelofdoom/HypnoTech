using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;

namespace HypnoTech.Ecommerce.Frontend.Services.Interfaces;

public interface ICatalogueQuoteService
{
    // Each requested selection is priced independently as one unit, in input order.
    Task<IReadOnlyList<CatalogueQuote>> QuoteAsync(IReadOnlyList<BasketItemSummary> selections,
        string countryCode, DateTimeOffset at, CancellationToken cancellationToken = default);

    // Use products already loaded by the host. Custom quote providers can retain their own lookup.
    Task<IReadOnlyList<CatalogueQuote>> QuoteProductsAsync(IReadOnlyList<MerchItem> products,
        IReadOnlyList<BasketItemSummary> selections, string countryCode, DateTimeOffset at,
        CancellationToken cancellationToken = default) => QuoteAsync(selections, countryCode, at, cancellationToken);
}
