using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using HandlebarsDotNet;
using HypnoTech.Common.Models;

namespace HypnoTech.Common.Emails.MailingLists;

internal sealed class MailingListEmail
{
    private readonly Func<string, string> _render;
    private readonly string _text;

    private MailingListEmail(Func<string, string> render, string text)
    {
        _render = render;
        _text = text;
    }

    internal static async Task<MailingListEmail> PrepareAsync(string directory, Uri origin, string subject,
        string message, CancellationToken cancellationToken)
    {
        var content = MailingListContent.Read(message, origin);
        var engine = Handlebars.Create();
        var path = Path.Combine(directory, "MailingList.hbs");
        var template = File.Exists(path)
            ? await File.ReadAllTextAsync(path, cancellationToken)
            : """
              <!doctype html><html><head><meta charset="utf-8"><title>{{Title}}</title>{{> Head}}</head>
              <body><div style="max-width:600px;margin:auto;font:16px/1.5 Arial,sans-serif">
              {{> Header}}<h1>{{Title}}</h1>{{{Body}}}{{> Footer}}</div></body></html>
              """;
        foreach (var name in new[] { "Head", "Header", "Footer" })
        {
            var partial = Path.Combine(directory, "Partials", name + ".hbs");
            engine.RegisterTemplate(name, File.Exists(partial)
                ? await File.ReadAllTextAsync(partial, cancellationToken) : "");
        }
        var render = engine.Compile(template);
        var body = content.Html;
        return new MailingListEmail(footer =>
        {
            var model = new UpdateModel();
            model.ApplyTemplate(origin.AbsoluteUri, new EmailTemplate
            {
                Subject = subject,
                Header = subject,
                Body = body + footer
            });
            var html = render(model);
            if (!html.Contains(footer, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("MailingList.hbs must include {{{Body}}}.");
            }
            return html;
        }, content.Text);
    }

    internal string Preview() => _render("<p><small>Subscribers will see their unsubscribe link here.</small></p>");

    internal Task SendAsync(IMailingListSender sender, string to, string subject, Uri unsubscribe,
        CancellationToken cancellationToken)
    {
        var html = unsubscribe == null ? Preview() :
            _render($"<p><small><a href=\"{WebUtility.HtmlEncode(unsubscribe.AbsoluteUri)}\">Unsubscribe</a></small></p>");
        var footer = unsubscribe == null ? "[Subscribers will see their unsubscribe link here.]" :
            $"Unsubscribe:\n{unsubscribe.AbsoluteUri}";
        return sender.SendHtmlAsync(to, subject, html, $"{_text}\n\n{footer}", cancellationToken);
    }

    private sealed class UpdateModel : BaseEmailViewModel
    {
        public override void AfterApply()
        {
        }
    }
}
