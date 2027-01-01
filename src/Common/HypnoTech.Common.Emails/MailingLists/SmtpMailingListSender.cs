using System;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;

namespace HypnoTech.Common.Emails.MailingLists;

internal sealed class SmtpMailingListSender(IConfigAdminRepository repository) : IMailingListSender
{
    public Task SendAsync(string to, string subject, string plainText, CancellationToken cancellationToken = default) =>
        SendHtmlAsync(to, subject, null, plainText, cancellationToken);

    public async Task SendHtmlAsync(string to, string subject, string html, string plainText,
        CancellationToken cancellationToken = default)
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
            BodyEncoding = Encoding.UTF8,
            Body = plainText
        };
        if (html != null)
        {
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, "text/html"));
        }
        await client.SendMailAsync(message, cancellationToken);
    }
}
