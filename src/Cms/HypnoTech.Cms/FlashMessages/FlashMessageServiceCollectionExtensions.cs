using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Cms.FlashMessages
{
    public static class FlashMessageServiceCollectionExtensions
    {
        public static IServiceCollection AddFlashMessage(this IServiceCollection services)
        {
            services.AddHttpContextAccessor();
            services.AddTransient<IFlashMessage, FlashMessage>();
            return services;
        }
    }
}
