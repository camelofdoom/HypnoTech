using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Frontend.Models
{
    public sealed record StripeReturnResponse(string Status, Order Order = null)
    {
        internal CheckoutOutcome Outcome { get; init; }
    }
}
