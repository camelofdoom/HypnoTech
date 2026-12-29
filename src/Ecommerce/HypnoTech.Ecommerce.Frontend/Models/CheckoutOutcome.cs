namespace HypnoTech.Ecommerce.Frontend.Models
{
    // Request-local only. A PayPal cancellation still needs proof of ownership and persisted status.
    internal sealed record CheckoutOutcome(bool IsPaid, string PendingCancellationId = null)
    {
        internal static readonly CheckoutOutcome Completed = new(true);
        internal static readonly CheckoutOutcome Cancelled = new(false);
    }
}
