using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Common.Emails.MailingLists;

public interface IMailingListSender
{
    Task SendAsync(string to, string subject, string plainText, CancellationToken cancellationToken = default);

    Task SendHtmlAsync(string to, string subject, string html, string plainText, CancellationToken cancellationToken = default) =>
        SendAsync(to, subject, plainText, cancellationToken);
}
