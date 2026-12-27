using System;
using System.Collections.Generic;
using System.Threading;

namespace HypnoTech.Common.Discovery;

/// <summary>A successful canonical route. Supply only the last public content change, never the scan time.</summary>
public sealed record SitemapPage(string Path, IReadOnlyList<string> Images = null, DateTimeOffset? Modified = null,
    int? PageNumber = null, bool Indexable = true, int StatusCode = 200);

public interface ISitemapProvider
{
    IAsyncEnumerable<SitemapPage> GetPagesAsync(CancellationToken cancellationToken = default);
}
