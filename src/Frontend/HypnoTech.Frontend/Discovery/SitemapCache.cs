using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Routing;
using HypnoTech.Common.Discovery;
using HypnoTech.Frontend.Metadata;

namespace HypnoTech.Frontend.Discovery;

public sealed class SitemapCache(DiscoveryOptions options, PublicUrls urls) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1);
    private long _revision;
    private string _key;
    private DateTimeOffset _expires;
    private IReadOnlyDictionary<string, byte[]> _documents;

    public void Invalidate() => Interlocked.Increment(ref _revision);

    internal async Task<IReadOnlyDictionary<string, byte[]>> GetAsync(string origin, string revision,
        IEnumerable<ISitemapProvider> providers, IReadOnlyList<RouteBatch> routes, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var key = $"{origin}|{revision}|{Interlocked.Read(ref _revision)}";
            if (_key != key || DateTimeOffset.UtcNow >= _expires)
            {
                _documents = await SitemapXml.BuildAsync(options, urls, providers, routes, token);
                _expires = DateTimeOffset.UtcNow.Add(options.CacheDuration);
                _key = key;
            }
            return _documents;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}
