using System;
using System.Collections.Generic;
using HypnoTech.Common.Extensions;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace HypnoTech.Common.UnitTests;

public sealed class LoggingExtensionsTests
{
    [Fact]
    public void Sensitive_requests_do_not_reach_sinks_but_aggregate_counts_do()
    {
        var sink = new MemorySink();
        using var logger = new LoggerConfiguration().Filter.ExcludeSensitiveRequests().WriteTo.Sink(sink).CreateLogger();
        logger.Information("Starting {Path}{QueryString}", "/other", "?token=synthetic");
        logger.ForContext("RequestPath", "/Checkout/StripeReturn")
            .Error(new Exception("buyer@example.test"), "Checkout failed");
        logger.Information("Request {RequestUri}", "https://example.test/v1/checkout/sessions/cs_test");
        logger.Warning("Order {Path}", "/settings/order/details/private");
        logger.Information("Assigned {DownloadCode}", "secret");
        logger.Information("Stripe checkout {Mode} paid {Paid}", "Test", 3);
        Assert.Equal("Stripe checkout {Mode} paid {Paid}", Assert.Single(sink.Events).MessageTemplate.Text);
    }

    private sealed class MemorySink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];
        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
