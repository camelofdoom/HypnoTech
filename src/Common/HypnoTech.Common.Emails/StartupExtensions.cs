using System;
using HypnoTech.Common.Emails.MailingLists;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HypnoTech.Common.Emails
{
    public static class StartupExtensions
    {
        public static IServiceCollection AddMailingList(this IServiceCollection services,
            string site, string list, Uri publicOrigin, string consentText, bool acceptSignups = true)
        {
            services.AddSingleton(new MailingListOptions(site, list, publicOrigin, consentText, acceptSignups));
            services.AddAntiforgery();
            services.AddMvcCore().AddRazorViewEngine().AddApplicationPart(typeof(MailingListEndpoints).Assembly);
            services.TryAddTransient<IMailingListSender, SmtpMailingListSender>();
            services.AddScoped<MailingListService>();
            return services;
        }

        public static void UseEmails(this IServiceCollection services)
        {
            services.TryAddTransient<IEmailService, EmailService>();
        }
    }
}
