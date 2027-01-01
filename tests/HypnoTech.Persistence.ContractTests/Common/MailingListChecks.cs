using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Emails.MailingLists;
using Xunit;

namespace HypnoTech.Persistence.ContractTests.Common;

internal static class MailingListChecks
{
    public static async Task VerifyAsync(IMailingListRepository repository, CancellationToken cancellationToken)
    {
        var sender = new Sender();
        var now = new DateTime(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc);
        const string wording = "Email me Lantern House news.";
        MailingListService List(string site, string list, bool open = true) =>
            new(new MailingListOptions(site, list, new Uri("https://example.test"), wording, open), repository, sender);

        var news = List("lantern", "news");
        var events = List("lantern", "events");
        var other = List("another", "news");
        var closed = List("lantern", "news", false);
        Task SubscribeAsync(MailingListService service, string address, bool optedIn = true) =>
            service.SubscribeFromPaidCheckoutAsync(address, optedIn, now, wording, cancellationToken);

        await SubscribeAsync(news, "first@example.test", false);
        await SubscribeAsync(news, "not an email");
        await SubscribeAsync(closed, "first@example.test");
        await news.SubscribeFromPaidCheckoutAsync("first@example.test", true, now, null, cancellationToken);
        Assert.Equal(0, await news.CountAsync(cancellationToken));

        await Task.WhenAll(SubscribeAsync(news, " First@example.test "), SubscribeAsync(news, "first@example.test"));
        await SubscribeAsync(events, "first@example.test");
        await SubscribeAsync(other, "first@example.test");
        Assert.Empty(sender.Messages);
        Assert.Equal(1, await news.CountAsync(cancellationToken));
        var first = Assert.Single(await news.SearchAsync("FIRST@", 0, 10, cancellationToken));
        Assert.Equal("first@example.test", first.Email);
        Assert.Equal(wording, first.ConsentText);
        Assert.Equal(now, first.ConsentedAtUtc);
        Assert.Empty(await news.SearchAsync(".*", 0, 10, cancellationToken));
        Assert.Empty(await news.SearchAsync(null, 1, 10, cancellationToken));

        var token = first.UnsubscribeToken;
        await events.UnsubscribeAsync(token, cancellationToken);
        Assert.False(await other.SendUpdateAsync(token, "News", "Hello", cancellationToken));
        Assert.True(await news.SendUpdateAsync(token, "News", "Hello", cancellationToken));
        var message = Assert.Single(sender.Messages);
        Assert.Equal(first.Email, message.Address);
        Assert.EndsWith($"https://example.test/mailing-list/unsubscribe?token={token}", message.Text);

        await closed.UnsubscribeAsync(token, cancellationToken);
        await closed.UnsubscribeAsync(token, cancellationToken);
        Assert.Empty(await news.SearchAsync(null, 0, 10, cancellationToken));
        Assert.Equal(1, await events.CountAsync(cancellationToken));
        Assert.Equal(1, await other.CountAsync(cancellationToken));
        Assert.False(await news.SendUpdateAsync(token, "News", "Hello", cancellationToken));

        await SubscribeAsync(news, first.Email);
        await news.UnsubscribeAsync(token, cancellationToken);
        var replacement = Assert.Single(await news.SearchAsync(null, 0, 10, cancellationToken));
        Assert.NotEqual(token, replacement.UnsubscribeToken);
        Assert.False(await news.SendUpdateAsync(token, "News", "Hello", cancellationToken));
        Assert.Single(sender.Messages);
    }

    private sealed class Sender : IMailingListSender
    {
        public List<(string Address, string Text)> Messages { get; } = [];

        public Task SendAsync(string to, string subject, string plainText, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Messages.Add((to, plainText));
            return Task.CompletedTask;
        }
    }
}
