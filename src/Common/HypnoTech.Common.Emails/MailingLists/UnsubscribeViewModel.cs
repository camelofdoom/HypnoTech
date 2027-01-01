namespace HypnoTech.Common.Emails.MailingLists;

public sealed class UnsubscribeViewModel(string token)
{
    public string Token { get; } = token;
    public bool Unsubscribed => Token == null;
}
