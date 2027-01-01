using System;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Dal.Retention;

public sealed class OrderRetentionService(IOrderRetentionRepository store, OrderRetentionOptions options)
{
    public Task<bool> SetHoldAsync(string paymentId, bool held, CancellationToken cancellationToken = default) =>
        store.SetHoldAsync(paymentId, held, cancellationToken);

    public Task<RetentionReport> PreviewAsync(CancellationToken cancellationToken = default) =>
        ScanAsync(true, cancellationToken);

    public Task<RetentionReport> ApplyAsync(CancellationToken cancellationToken = default) =>
        options.EnableWritesAfterPreview ? ScanAsync(false, cancellationToken)
            : throw new InvalidOperationException("Review a preview and enable retention writes first.");

    private async Task<RetentionReport> ScanAsync(bool preview, CancellationToken token)
    {
        options.Validate();
        token.ThrowIfCancellationRequested();
        var report = new RetentionReport { Preview = preview };
        var now = options.Clock.GetUtcNow().UtcDateTime;
        string after = null;
        // Process orders first. If a recipient still needs clearing, final disposal waits until the next run.
        while (true)
        {
            var orders = await store.ReadOrdersAsync(after, options.BatchSize, token);
            foreach (var order in orders)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    await ProcessOrderAsync(order, now, report, token);
                }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    report.Errors++;
                }
            }
            if (orders.Count < options.BatchSize)
            {
                break;
            }
            after = orders[^1].PaymentId;
            if (string.IsNullOrEmpty(after))
            {
                throw new InvalidOperationException("Order cursor missing.");
            }
        }

        after = null;
        while (true)
        {
            var collections = await store.ReadCodesAsync(after, options.BatchSize, token);
            foreach (var collection in collections)
            {
                foreach (var code in collection.Codes)
                {
                    token.ThrowIfCancellationRequested();
                    if (string.IsNullOrEmpty(code.AssignedTo) || code.AssignedTo == DownloadCode.RemovedRecipient)
                    {
                        continue;
                    }
                    if (code.AssignedAtUtc.GetValueOrDefault() == default)
                    {
                        report.UnknownDate++;
                        continue;
                    }
                    try
                    {
                        if (code.AssignedAtUtc.Value.AddMonths(options.AssignmentMonths) > now)
                        {
                            report.NotDue++;
                            continue;
                        }
                        if (code.AssignmentGroup != null && !await store.CanClearRecipientAsync(code.AssignmentGroup, token))
                        {
                            report.NeedsReview++;
                        }
                        else if (preview || await store.ClearRecipientAsync(collection.Id, code, token))
                        {
                            report.RecipientsCleared++;
                        }
                        else
                        {
                            report.Changed++;
                        }
                    }
                    catch (Exception) when (!token.IsCancellationRequested)
                    {
                        report.Errors++;
                    }
                }
            }
            if (collections.Count < options.BatchSize)
            {
                break;
            }
            after = collections[^1].Id;
        }
        return report;
    }

    private async Task ProcessOrderAsync(Order order, DateTime now, RetentionReport report, CancellationToken token)
    {
        if (order.RetentionHold == true)
        {
            report.Held++;
            return;
        }
        if (order.Status is not ("CANCELLED" or "SHIPPED"))
        {
            report.NeedsReview++;
            return;
        }
        var cancelled = order.Status == "CANCELLED";
        var date = cancelled ? order.CancelledAtUtc : order.ShippedAtUtc;
        if (date.GetValueOrDefault() == default)
        {
            report.UnknownDate++;
            return;
        }
        var due = cancelled ? date.Value.AddDays(options.CancellationDays) : date.Value.AddMonths(options.ShipmentMonths);
        if (now < due)
        {
            report.NotDue++;
            return;
        }
        if (order.PromotionReservationId != null && await store.HasReservationAsync(order.PromotionReservationId, token))
        {
            report.NeedsReview++;
            return;
        }
        if (cancelled)
        {
            if (order.PaymentProvider != "Stripe" || order.SaleId != null || order.ShippedAtUtc != null)
            {
                report.NeedsReview++;
            }
            else if (report.Preview || await store.DeleteAsync(order, token))
            {
                report.CancelledOrdersDeleted++;
            }
            else
            {
                report.Changed++;
            }
            return;
        }

        var deadline = order.DateTime == default ? null :
            options.AccountingDeadlineUtc?.Invoke(DateTime.SpecifyKind(order.DateTime, DateTimeKind.Utc));
        if (deadline == null || deadline > now)
        {
            if (order.RedactedAtUtc != null)
            {
                report.NotDue++;
            }
            else if (report.Preview || await store.RedactAsync(order, now, token))
            {
                report.OrdersRedacted++;
            }
            else
            {
                report.Changed++;
            }
            return;
        }
        if (deadline.Value.Kind != DateTimeKind.Utc || deadline <= order.DateTime ||
            (order.AssignmentGroup != null && await store.HasRecipientsAsync(order.AssignmentGroup, token)))
        {
            report.NeedsReview++;
            return;
        }
        if (report.Preview || await store.DeleteAsync(order, token))
        {
            report.SalesDeleted++;
        }
        else
        {
            report.Changed++;
        }
    }
}
