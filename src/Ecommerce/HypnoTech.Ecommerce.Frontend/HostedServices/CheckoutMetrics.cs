using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HypnoTech.Ecommerce.Frontend.HostedServices;

// Flush counts outside request scopes so logs cannot inherit request identifiers or URLs.
public sealed class CheckoutMetrics(ILogger<CheckoutMetrics> logger) : BackgroundService
{
    private readonly Totals _live = new();
    private readonly Totals _test = new();

    internal enum Outcome { PageRequest, Started, Paid, Expired, ClosedEarly, Failed }

    internal void Count(bool live, Outcome outcome) => (live ? _live : _test).Increment(outcome);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                Flush();
            }
        }
        finally
        {
            Flush();
        }
    }

    private void Flush()
    {
        _test.Write(logger, "Test");
        _live.Write(logger, "Live");
    }

    private sealed class Totals
    {
        private readonly long[] _counts = new long[Enum.GetValues<Outcome>().Length];

        public void Increment(Outcome outcome) => Interlocked.Increment(ref _counts[(int)outcome]);

        private long Take(Outcome outcome) => Interlocked.Exchange(ref _counts[(int)outcome], 0);

        public void Write(ILogger logger, string mode)
        {
            var requests = Take(Outcome.PageRequest);
            var started = Take(Outcome.Started);
            var paid = Take(Outcome.Paid);
            var expired = Take(Outcome.Expired);
            var early = Take(Outcome.ClosedEarly);
            var failed = Take(Outcome.Failed);
            if (requests + started + paid + expired + early + failed == 0)
            {
                return;
            }

            logger.LogInformation("Stripe checkout {Mode}: requests {Requests}, started {Started}, paid {Paid}, expired {Expired}, closed early {ClosedEarly}, failed {Failed}",
                mode, requests, started, paid, expired, early, failed);
        }
    }
}
