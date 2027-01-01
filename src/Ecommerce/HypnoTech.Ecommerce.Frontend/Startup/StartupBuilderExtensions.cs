using System;
using HypnoTech.Common.Emails;
using HypnoTech.Ecommerce.Frontend.HostedServices;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Services;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Ecommerce.Frontend.Startup
{
    public static class StartupBuilderExtensions
    {
        public static void AddEcommerce(this IServiceCollection services, IConfiguration configuration)
            => services.AddEcommerce(configuration, null);

        public static void AddEcommerce(this IServiceCollection services, IConfiguration configuration,
            Action<CatalogueOptions> configure)
        {
            if (configure != null)
            {
                services.Configure(configure);
            }
            if (configuration.GetValue<bool>("Ecommerce:LogCheckoutMetrics"))
            {
                services.AddSingleton<CheckoutMetrics>();
                services.AddHostedService(provider => provider.GetRequiredService<CheckoutMetrics>());
            }
            services.AddHttpContextAccessor();
            services.AddScoped<PendingStripeCheckout>();
            services.AddScoped<ICatalogueQuoteService, CatalogueQuoteService>();
            services.AddScoped<IPromotionService, PromotionService>();
            services.AddTransient<IBasketService, BasketService>();
            services.AddTransient<ICheckoutService, CheckoutService>();
            services.AddTransient<IPayPalService, PayPalService>();
            services.AddTransient<IStripeService, StripeService>();
            services.AddScoped<CheckoutConfiguration>();
            services.UseEmails();
            services.Configure<ECommerceOptions>(configuration.GetSection("ecommerce"));
        }
    }
}
