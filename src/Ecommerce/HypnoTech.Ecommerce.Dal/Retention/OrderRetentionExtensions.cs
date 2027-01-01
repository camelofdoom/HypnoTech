using System;
using HypnoTech.Ecommerce.Dal.HostedServices;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Ecommerce.Dal.Retention;

public static class OrderRetentionExtensions
{
    public static IServiceCollection AddOrderRetention(this IServiceCollection services, OrderRetentionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        services.AddSingleton(options);
        services.AddScoped<OrderRetentionService>();
        if (options.RunDaily)
        {
            services.AddHostedService<OrderRetentionWorker>();
        }
        return services;
    }
}
