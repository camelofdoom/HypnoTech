using System;
using Serilog;
using Serilog.Configuration;
using Serilog.Events;

namespace HypnoTech.Common.Extensions
{
    public static class LoggingExtensions
    {
        // Filter the entire event before dispatch. Its rendered text or exception can repeat a URL.
        public static LoggerConfiguration ExcludeSensitiveRequests(this LoggerFilterConfiguration filter) =>
            filter.ByExcluding(evt =>
            {
                foreach (var (key, value) in evt.Properties)
                {
                    if (key is "PaymentId" or "PayerId" or "SaleId" or "EmailAddress" or "DownloadCode" or
                        "AssignedTo" or "Token" or "ClientSecret" or "SessionId")
                    {
                        return true;
                    }
                    if (value is not ScalarValue { Value: string text })
                    {
                        continue;
                    }
                    if (key is "QueryString" or "RequestQuery" && text.Length != 0)
                    {
                        return true;
                    }
                    if (key is "Path" or "RequestPath" or "RequestUri" or "RequestUrl" or "Uri" or "Url")
                    {
                        if (text.Contains('?') || text.Contains("/checkout", StringComparison.OrdinalIgnoreCase) ||
                            text.Contains("/mailing-list/", StringComparison.OrdinalIgnoreCase) ||
                            text.Contains("/settings/mailinglists", StringComparison.OrdinalIgnoreCase) ||
                            text.Contains("/settings/order", StringComparison.OrdinalIgnoreCase) ||
                            text.Contains("/settings/codes", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
                return false;
            });

        public static LoggerConfiguration WithSiteName(this LoggerEnrichmentConfiguration enrich, string siteName)
        {
            if (enrich == null)
            {
                throw new ArgumentNullException(nameof(enrich));
            }

            SiteNameEnricher.SiteName = siteName;

            return enrich.With<SiteNameEnricher>();
        }
    }
}
