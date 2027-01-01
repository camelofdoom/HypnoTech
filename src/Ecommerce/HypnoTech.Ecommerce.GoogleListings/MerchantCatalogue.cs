using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using HypnoTech.Frontend.Metadata;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace HypnoTech.Ecommerce.GoogleListings;

public sealed record MerchantPage(object JsonLd, IReadOnlyList<BasketItemDetails> Prices);

public sealed class MerchantCatalogue(IMerchRepository repository, ICatalogueQuoteService quotes,
    MerchantOptions options, IOptions<ECommerceOptions> shop, PublicUrls urls, LinkGenerator links)
{
    // Only the canonical origin can serve public offers. Never build links from request headers.
    internal bool CanPublish(HttpRequest request)
    {
        var origin = new Uri(urls.Absolute("/"));
        return shop.Value.Enabled && options.StoreOpen()
            && string.Equals(origin.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(origin.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<MerchantPage> PageAsync(HttpRequest request, MerchItem product, DateTimeOffset at,
        CancellationToken cancellationToken = default)
    {
        if (!options.PublishMarkup || !CanPublish(request))
        {
            return null;
        }

        var (report, prices) = await BuildAsync([product], at, cancellationToken);
        var result = report.Products.SingleOrDefault();
        return new(result == null ? null : MerchantMarkup.Create(result, options.Seller), prices);
    }

    // For trusted server-side validation and the feed. No diagnostics route is registered.
    public async Task<MerchantReport> ReviewAsync(DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!shop.Value.Enabled || !options.StoreOpen())
        {
            return new([], [new(null, null, "Store disabled")]);
        }

        var products = await repository.GetMerchFlattenedAsync(cancellationToken);
        return (await BuildAsync(products, at, cancellationToken)).Report;
    }

    private async Task<(MerchantReport Report, BasketItemDetails[] Prices)> BuildAsync(
        IReadOnlyList<MerchItem> products, DateTimeOffset at, CancellationToken token)
    {
        var issues = new List<MerchantIssue>();
        var eligible = new List<MerchItem>();
        var units = new List<BasketItemSummary>();
        foreach (var product in products)
        {
            token.ThrowIfCancellationRequested();
            var reason = !options.IsPublished(product) ? "Unpublished product"
                : options.ExternalOnly(product) ? "External-only product" : null;
            if (reason != null)
            {
                issues.Add(new(product.Id, null, reason));
                continue;
            }
            eligible.Add(product);
            foreach (var id in (product.Options ?? []).Select(o => o.Id).DefaultIfEmpty())
            {
                units.Add(new() { MerchId = product.Id, OptionId = id });
            }
        }
        if (units.Count == 0)
        {
            return (new([], issues), []);
        }

        // One independent batch per country. Never combine different prices into a single offer.
        var batches = new List<IReadOnlyList<CatalogueQuote>>();
        foreach (var market in options.Markets)
        {
            batches.Add(await quotes.QuoteProductsAsync(eligible, units, market.Country, at, token));
        }

        var rows = new List<MerchantOffer>();
        var projection = new MerchantProjection(options, urls, links, issues);
        for (var i = 0; i < units.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var row = projection.Offer(units[i], batches.Select(batch => batch[i]).ToArray());
            if (row != null)
            {
                rows.Add(row);
            }
        }
        return (new(projection.Products(rows), issues), batches[0].Select(q => q.PriceLine).ToArray());
    }
}
