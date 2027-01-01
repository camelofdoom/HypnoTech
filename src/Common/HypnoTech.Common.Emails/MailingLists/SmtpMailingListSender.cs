using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;

namespace HypnoTech.Common.Emails.MailingLists;

internal sealed class SmtpMailingListSender(IConfigAdminRepository repository) : IMailingListSender
{
    public async Task SendAsync(string to, string subject, string plainText, CancellationToken cancellationToken = default)
    {
        var config = (await repository.GetConfigAsync(cancellationToken))?.Email;
        if (config?.EnableEmails != true)
        {
            throw new InvalidOperationException("Mailing list delivery is disabled.");
        }

        using var client = new SmtpClient(config.SmtpServer, config.SmtpPort)
        {
            EnableSsl = config.UseStartTls,
            Credentials = new NetworkCredential(config.MailboxUser, config.MailboxPassword)
        };
        using var message = new MailMessage(config.Sender, to)
        {
            Subject = subject,
            IsBodyHtml = false,
            Body = plainText
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}
