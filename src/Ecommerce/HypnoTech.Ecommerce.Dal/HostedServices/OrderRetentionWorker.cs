using System;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Retention;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HypnoTech.Ecommerce.Dal.HostedServices;

internal sealed class OrderRetentionWorker(IServiceScopeFactory scopes, OrderRetentionOptions options,
    ILogger<OrderRetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), options.Clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<OrderRetentionService>();
                var report = options.EnableWritesAfterPreview
                    ? await service.ApplyAsync(stoppingToken) : await service.PreviewAsync(stoppingToken);
                logger.LogInformation("Order retention {@Report}", report);
                if (report.Errors > 0)
                {
                    logger.LogWarning("Order retention failed for {Count} records", report.Errors);
                }
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Order retention stopped before completing the scan");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
