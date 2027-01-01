using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.MailingLists;
using HypnoTech.Common.Dal.Repositories;

namespace HypnoTech.Common.Emails.MailingLists;

public sealed class MailingListService(
    MailingListOptions options, IMailingListRepository repository, IMailingListSender sender)
{
    // Only the verified payment handler should call this, using the saved checkbox and timestamp.
    public Task SubscribeFromPaidCheckoutAsync(string email, bool optedIn, DateTime consentedAtUtc,
        string consentText, CancellationToken cancellationToken = default)
    {
        if (!optedIn || !options.AcceptSignups || consentText != options.ConsentText ||
            consentedAtUtc.Kind != DateTimeKind.Utc || consentedAtUtc == default)
        {
            return Task.CompletedTask;
        }

        var address = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(address) || address.Length > 254 || address.Any(char.IsControl) ||
            !MailAddress.TryCreate(address, out var parsed) || parsed.Address != address)
        {
            return Task.CompletedTask;
        }

        // The same scope and normalised address always produce the same primary key on both stores.
        var id = SHA256.HashData(Encoding.UTF8.GetBytes($"{options.Scope}:{address}"));
        return repository.AddAsync(new MailingListSubscriber
        {
            Id = Convert.ToHexString(id),
            Scope = options.Scope,
            Email = address,
            ConsentText = consentText,
            ConsentedAtUtc = consentedAtUtc,
            UnsubscribeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        }, cancellationToken);
    }

    public Task<long> CountAsync(CancellationToken cancellationToken = default) =>
        repository.CountAsync(options.Scope, cancellationToken);

    public Task<IReadOnlyList<MailingListSubscriber>> SearchAsync(
        string term, int skip, int take, CancellationToken cancellationToken = default) =>
        repository.SearchAsync(options.Scope, term?.Trim().ToLowerInvariant(), skip, take, cancellationToken);

    public Task UnsubscribeAsync(string token, CancellationToken cancellationToken = default) =>
        token is { Length: 64 } ? repository.RemoveAsync(options.Scope, token, cancellationToken) : Task.CompletedTask;

    // Resolve the recipient at send time so a queued update respects an intervening unsubscribe.
    public async Task<bool> SendUpdateAsync(string token, string subject, string message,
        CancellationToken cancellationToken = default)
    {
        var subscriber = await repository.FindAsync(options.Scope, token, cancellationToken);
        if (subscriber == null)
        {
            return false;
        }

        var link = new Uri(options.PublicOrigin, MailingListEndpoints.Path + "?token=" + subscriber.UnsubscribeToken);
        await sender.SendAsync(subscriber.Email, subject, $"{message}\n\nUnsubscribe:\n{link}", cancellationToken);
        return true;
    }
}
