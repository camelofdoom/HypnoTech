using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Frontend.Discovery;

public sealed record PublishedFamily(RouteScope Scope,
    Func<IServiceProvider, PublicRoute, CancellationToken, Task<bool>> IsPublishedAsync);

public sealed class DiscoveryOptions
{
    public List<PublishedFamily> Families { get; } = [];
    public bool PublishSitemap { get; set; }
    public string RobotsRules { get; set; }
    public Func<string, bool> ExcludePath { get; set; } = _ => false;
    public int MaxUrls { get; set; } = 50_000;
    public int MaxBytes { get; set; } = 52_428_800;
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(5);
}

public static class DiscoveryRegistration
{
    public static IServiceCollection AddPublicDiscovery(this IServiceCollection services, Action<DiscoveryOptions> configure)
    {
        var options = new DiscoveryOptions();
        configure(options);
        if (options.MaxUrls is < 1 or > 50_000 || options.MaxBytes is < 256 or > 52_428_800)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "Invalid sitemap count or byte limit.");
        }
        services.AddSingleton(options);
        services.AddSingleton<SitemapCache>();
        return services;
    }
}
