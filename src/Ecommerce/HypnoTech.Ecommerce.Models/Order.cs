using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HypnoTech.Ecommerce.Models
{
    public class Order
    {
        /// <summary>First dispatch in UTC. Starts the period for keeping the delivery address and contact details.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public DateTime? ShippedAtUtc { get; set; }

        /// <summary>When the shop recorded a provider-verified unpaid cancellation. A browser cancellation leaves this unset.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public DateTime? CancelledAtUtc { get; set; }

        /// <summary>Time the cleanup job removed personal details. A redacted order no longer has a public receipt.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public DateTime? RedactedAtUtc { get; set; }

        /// <summary>True pauses cleanup for the order and its download recipients, for example during a return.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool? RetentionHold { get; set; }

        /// <summary>Opaque link to download codes issued for this order. Used to check holds without copying the payment ID.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string AssignmentGroup { get; set; }

        /// <summary>Version of the checked mailing list offer on a pending Stripe session. Cleared on completion or cancellation.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string MailingListConsent { get; set; }

        public DateTime DateTime { get; set; }

        public string PaymentId { get; set; }

        /// <summary>Links the order to reserved promotion uses so payment can redeem them or cancellation can release them.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string PromotionReservationId { get; set; }

        // Stripe Checkout uses session IDs. Existing PayPal records require no migration.
        public string PaymentProvider => PaymentId?.StartsWith("cs_", StringComparison.Ordinal) == true
            ? "Stripe" : "PayPal";

        public string SaleId { get; set; }

        public string SaleUrl { get; set; }

        public string PayerId { get; set; }

        public string Status { get; set; }

        // Postage includes the surcharge. Older orders only recorded the combined price.
        public decimal? TrackingSurcharge { get; set; }

        public decimal SpecialDeliveryCost => TrackingSurcharge ?? 0m;

        public bool Tracked { get; set; }

        public decimal Postage { get; set; }

        public string PostageDisplay => Postage.ToString("C", new CultureInfo("en-GB"));

        public decimal Total { get; set; }

        public string TotalDisplay => Total.ToString("C", new CultureInfo("en-GB"));

        public decimal Discount => Items?.Sum(item => item.Quantity * (item.UnitDiscount ?? 0m)) ?? 0m;

        public string DiscountDisplay => Discount > 0m ? Discount.ToString("C", new CultureInfo("en-GB")) : null;

        public DeliveryDiscount DeliveryDiscount { get; set; }

        public string PromotionCode => DeliveryDiscount?.PromotionCode ??
            Items?.FirstOrDefault(item => !string.IsNullOrEmpty(item.PromotionCode))?.PromotionCode;

        public decimal SubTotal { get; set; }

        public string SubTotalDisplay => SubTotal.ToString("C", new CultureInfo("en-GB"));

        public List<OrderItem> Items { get; set; }

        public PostageAddress Address { get; set; }

        public string EmailAddress { get; set; }

        public List<string> DownloadCodeIds { get; set; }
    }
}

