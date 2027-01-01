using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Common.Emails.MailingLists;

public interface IMailingListSender
{
    Task SendAsync(string to, string subject, string plainText, CancellationToken cancellationToken = default);
}
