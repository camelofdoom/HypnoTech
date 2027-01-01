using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using HypnoTech.Common.Discovery;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Frontend;

/// <summary>The host maps published products to their canonical detail page, or null to omit.</summary>
public sealed class ProductSitemapProvider(IMerchRepository repository, Func<MerchItem, SitemapPage> page)
    : ISitemapProvider
{
    public async IAsyncEnumerable<SitemapPage> GetPagesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var product in (await repository.GetMerchFlattenedAsync(cancellationToken))
            .OrderBy(item => item.Slug, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrWhiteSpace(product.Slug) && page(product) is { } entry)
            {
                yield return entry;
            }
        }
    }
}
