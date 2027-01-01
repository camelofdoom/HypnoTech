using System;

namespace HypnoTech.Common.Dal.MailingLists;

public sealed class MailingListSubscriber
{
    public required string Id { get; init; }
    public required string Scope { get; init; }
    public required string Email { get; init; }
    public required string ConsentText { get; init; }
    public required DateTime ConsentedAtUtc { get; init; }
    public required string UnsubscribeToken { get; init; }
}
