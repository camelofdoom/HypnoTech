using System;
using System.Text.Json.Serialization;

namespace HypnoTech.Ecommerce.Models.Basket
{
    public class BasketItemDetails
    {
        internal MerchItem Product { get; }

        private readonly string _name;

        private readonly string _option;

        public string DisplayName => string.IsNullOrEmpty(_option) ? _name : $"{_name} ({_option})";

        public int Quantity { get; set; }

        public decimal RowPrice => UnitPrice * Quantity;

        public decimal OriginalUnitPrice { get; }

        public decimal UnitPrice => OriginalUnitPrice - UnitDiscount;

        public decimal UnitDiscount { get; }

        public decimal Discount => UnitDiscount * Quantity;

        internal bool Limited { get; }

        public string PromotionId { get; }

        public string PromotionName { get; }

        public string PromotionCode { get; }

        public BasketItemSummary Summary { get; set; }

        [JsonIgnore] // Keep the serialized Stripe retry fingerprint stable.
        public bool CanBuy { get; }

        public string DownloadCodeId { get; set; }

        public BasketItemDetails()
        {

        }

        internal BasketItemDetails(BasketItemDetails line, int quantity, Promotion promotion, decimal unitDiscount)
        {
            Product = line.Product;
            CanBuy = line.CanBuy;
            Summary = line.Summary;
            _name = line._name;
            _option = line._option;
            DownloadCodeId = line.DownloadCodeId;
            OriginalUnitPrice = line.OriginalUnitPrice;
            Quantity = quantity;
            Limited = promotion?.MaximumTotalUses != null;
            PromotionId = promotion?.Id;
            PromotionName = promotion?.Name;
            PromotionCode = promotion?.Code?.Trim();
            UnitDiscount = unitDiscount;
        }

        public BasketItemDetails(MerchItem item, BasketItemSummary summary)
        {
            Product = item;
            Summary = summary;
            _name = item.Name;
            Quantity = 1;
            var selection = MerchSelection.Resolve(item, summary.OptionId)
                ?? throw new ArgumentException("Invalid product option.", nameof(summary));
            CanBuy = selection.CanBuy;
            OriginalUnitPrice = selection.Price ?? 0m;
            DownloadCodeId = item.DownloadCodeId;
            _option = selection.Option?.Name;
        }
    }
}
