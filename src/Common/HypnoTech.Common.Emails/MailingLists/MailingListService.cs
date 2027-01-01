using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.MailingLists;
using HypnoTech.Common.Dal.Repositories;
using Microsoft.Extensions.Hosting;

namespace HypnoTech.Common.Emails.MailingLists;

public sealed class MailingListService(
    MailingListOptions options, IMailingListRepository repository, IMailingListSender sender)
{
    private readonly string _templates = Path.Combine(AppContext.BaseDirectory, "EmailTemplates");

    public MailingListService(MailingListOptions options, IMailingListRepository repository, IMailingListSender sender,
        IHostEnvironment environment) : this(options, repository, sender)
    {
        _templates = Path.Combine(environment.ContentRootPath, "EmailTemplates");
    }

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

    private Task<MailingListEmail> PrepareAsync(string subject, string message, CancellationToken cancellationToken) =>
        MailingListEmail.PrepareAsync(_templates, options.PublicOrigin, subject, message, cancellationToken);

    public async Task<string> PreviewAsync(string subject, string message, CancellationToken cancellationToken = default) =>
        (await PrepareAsync(subject, message, cancellationToken)).Preview();

    public async Task SendTestAsync(string to, string subject, string message, CancellationToken cancellationToken = default)
    {
        var email = await PrepareAsync(subject, message, cancellationToken);
        await email.SendAsync(sender, to, "[Test] " + subject, null, cancellationToken);
    }

    public async Task<(int Sent, int Skipped, int Failed)> SendToAllAsync(
        string subject, string message, CancellationToken cancellationToken = default)
    {
        var email = await PrepareAsync(subject, message, cancellationToken);
        var subscribers = await SearchAsync(null, 0, int.MaxValue, cancellationToken);
        var sent = 0;
        var skipped = 0;
        var failed = 0;
        foreach (var subscriber in subscribers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await SendUpdateAsync(subscriber.UnsubscribeToken, subject, email, cancellationToken))
                {
                    sent++;
                }
                else
                {
                    skipped++;
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
            }
        }

        return (sent, skipped, failed);
    }

    // Resolve the recipient at send time so a queued update respects an intervening unsubscribe.
    public async Task<bool> SendUpdateAsync(string token, string subject, string message,
        CancellationToken cancellationToken = default)
    {
        var email = await PrepareAsync(subject, message, cancellationToken);
        return await SendUpdateAsync(token, subject, email, cancellationToken);
    }

    private async Task<bool> SendUpdateAsync(string token, string subject, MailingListEmail email,
        CancellationToken cancellationToken)
    {
        var subscriber = await repository.FindAsync(options.Scope, token, cancellationToken);
        if (subscriber == null)
        {
            return false;
        }

        var link = new Uri(options.PublicOrigin, MailingListEndpoints.Path + "?token=" + subscriber.UnsubscribeToken);
        await email.SendAsync(sender, subscriber.Email, subject, link, cancellationToken);
        return true;
    }
}
