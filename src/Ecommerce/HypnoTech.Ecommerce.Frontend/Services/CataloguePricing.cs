using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;

namespace HypnoTech.Ecommerce.Frontend.Services;

internal static class CataloguePricing
{
    internal static async Task<Promotion[]> ReadAsync(ECommerceOptions options, IPromotionRepository repository,
        CancellationToken cancellationToken)
    {
        if (!options.PromotionsEnabled)
        {
            return [];
        }
        if (repository == null)
        {
            throw new InvalidOperationException("Promotions require an IPromotionRepository.");
        }
        return (await repository.GetPromotionsAsync(cancellationToken)).ToArray();
    }

    internal static (BasketItemDetails Item, decimal? Delivery) Calculate(MerchSelection selection,
        Promotion[] promotions, DateTimeOffset at, (string Region, decimal Postage)? delivery = null)
    {
        var unit = new BasketItemSummary { MerchId = selection.Product.Id, OptionId = selection.Option?.Id };
        if (!selection.CanBuy)
        {
            return (new BasketItemDetails(selection.Product, unit), delivery?.Postage);
        }

        var pricing = new BasketPricing(new BasketSummary { Items = [unit] }, [selection.Product])
        {
            Delivery = delivery
        };
        var basket = pricing.Calculate(promotions.Where(p => string.IsNullOrWhiteSpace(p.Code) &&
            p.Type is PromotionType.Sale or PromotionType.FreeDelivery), at);
        return (basket.Items.Single(), delivery?.Postage - (basket.DeliveryDiscount?.Amount ?? 0m));
    }
}
