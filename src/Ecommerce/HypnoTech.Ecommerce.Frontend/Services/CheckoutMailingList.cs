using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Emails.MailingLists;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Models;
using Microsoft.Extensions.Logging;

namespace HypnoTech.Ecommerce.Frontend.Services;

public sealed class CheckoutMailingList
{
    private readonly MailingListService _service;
    private readonly ILogger<CheckoutMailingList> _logger;

    internal CheckoutMailingList(MailingListOptions options, string privacyPath, MailingListService service,
        ILogger<CheckoutMailingList> logger)
    {
        _service = service;
        _logger = logger;
        if (options.AcceptSignups)
        {
            var version = SHA256.HashData(Encoding.UTF8.GetBytes($"{options.Scope}\n{options.ConsentText}"));
            Offer = new MailingListOffer(options.ConsentText, privacyPath, Convert.ToHexString(version));
        }
    }

    internal MailingListOffer Offer { get; }

    internal async Task SubscribeAsync(Order paid, string version, CancellationToken cancellationToken)
    {
        if (Offer == null || version != Offer.Version)
        {
            return;
        }

        try
        {
            // Stripe supplies the session creation time in UTC. SQL Server returns it without a Kind.
            await _service.SubscribeFromPaidCheckoutAsync(paid.EmailAddress, true,
                DateTime.SpecifyKind(paid.DateTime, DateTimeKind.Utc), Offer.ConsentText, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Could not add the paid checkout to the mailing list");
        }
    }
}
