using System;
using System.Text.RegularExpressions;

namespace HypnoTech.Common.Emails.MailingLists;

public sealed class MailingListOptions
{
    public MailingListOptions(string site, string list, Uri publicOrigin, string consentText, bool acceptSignups = true)
    {
        const string key = @"\A[a-z0-9_-]{1,64}\z";
        if (!Regex.IsMatch(site, key) || !Regex.IsMatch(list, key))
        {
            throw new ArgumentException("Use short lowercase site and list keys.");
        }
        if (publicOrigin is not { IsAbsoluteUri: true, Scheme: "https", AbsolutePath: "/", Query: "", Fragment: "", UserInfo: "" })
        {
            throw new ArgumentException("Use the public HTTPS origin without a path.", nameof(publicOrigin));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(consentText);
        Scope = $"{site}/{list}";
        PublicOrigin = publicOrigin;
        ConsentText = consentText;
        AcceptSignups = acceptSignups;
    }

    public string Scope { get; }
    public Uri PublicOrigin { get; }
    public string ConsentText { get; }
    public bool AcceptSignups { get; }
}
