# Order retention

Introduced in [1.4.0-rc.1](../releases/v1.4.0-rc.1.md). Cleanup is off by default. Each host
uses its configured ecommerce database. Use separate databases for isolated shops.

## Start with a preview

1. Back up the database. For EF Core, generate and apply the host migration using
   the new ecommerce model before starting either host. See the example
   [PostgreSQL](../../examples/HypnoTech.Demo.Admin/Persistence/PostgreSql/Migrations)
   and [SQL Server](../../examples/HypnoTech.Demo.Admin/Persistence/SqlServer/Migrations)
   migrations. The seven new columns are nullable. Existing address columns
   can already be null. EF can report an optional dependent warning because an
   address with every column null now reads as an absent address.
2. Upgrade both Admin and Website together. MongoDB needs no rewrite. Older
   readers may reject the new fields. Register the policy in **both** hosts to
   record new transitions even when automatic cleanup is off.
3. Review a preview before enabling writes on one host. Avoid manually changing
   holds during a run. A single daily job is enough for a small shop.

```csharp
using HypnoTech.Ecommerce.Dal.Retention;

services.AddOrderRetention(new OrderRetentionOptions
{
    CancellationDays = 30,
    ShipmentMonths = 12,
    AssignmentMonths = 12,
    BatchSize = 100,
    EnableWritesAfterPreview = false,
    RunDaily = false
});
```

Resolve the scoped service from a trusted maintenance command or host scope.
There is no public endpoint or additional CMS form.

```csharp
await using var scope = host.Services.CreateAsyncScope();
var retention = scope.ServiceProvider.GetRequiredService<OrderRetentionService>();
var preview = await retention.PreviewAsync(cancellationToken);
```

Preview reads the database without changing records. The report contains counts
only. Check held, undated, unresolved and failed records before enabling cleanup.
`SetHoldAsync(paymentId, true, cancellationToken)` explicitly places a hold on an
order and its linked code recipients. Pass `false` to release it. Check the returned
boolean for a matching order. Apply holds for outstanding returns, disputes, refunds
and legal needs. The engine cannot infer them from payment status.

Set `RunDaily` to schedule one pass at startup and every 24 hours thereafter.
The worker previews until the operator sets `EnableWritesAfterPreview` to true.
That flag also enables manual `ApplyAsync(cancellationToken)`. It records an
operator decision, with no preview history stored. Only enable it on the host
doing cleanup. Review Information logs for aggregate reports and warnings for
errors. Each page contains up to `BatchSize` orders or code collections. The
service processes all pages, skipping changed records and counting errors.

## What is eligible

- Verified unpaid Stripe expiries, early closures and asynchronous failures
  start the cancellation clock when the engine records the event. Signed
  webhooks and verified provider responses are the sources. Browser visits and
  ordinary cancellation calls do not establish eligibility. Active promotion
  reservations block disposal. Resolve uncertain payments separately.
- First dispatch starts the shipment clock. Paid but unshipped orders stay
  intact. After the cutoff, the engine removes the address, email, secondary
  provider identifiers, sale link and download collection IDs. Stripe receipt
  links then return 404. Totals, items, discounts, postage and the restricted
  payment key remain. Treat this as personal data.
- Code assignment starts its own clock. An opaque group links order assignments
  to their order for hold checks without copying the payment key. A linked
  recipient requires a shipped, unheld order. Manually assigned codes have no
  order link. The recipient becomes `[removed]` and the code loses its group.
  The assignment timestamp prevents reuse. The non-email marker also keeps
  older allocators from treating a used code as available.
- Dates missing from legacy records count as unknown. Never infer dispatch,
  assignment or verified cancellation from order creation. Backfill only from
  independent evidence on a reviewed copy.
- Final sales deletion is **off** unless the host supplies
  `AccountingDeadlineUtc`, a function from the stored UTC order date to a UTC
  deadline or null. Choose the rule for the shop's accounting period. The
  shipment window must also have elapsed. Outstanding linked recipients block
  final deletion until a subsequent pass. A held order stays intact.

The worker checks status and holds before writing. MongoDB order and code
documents are separate writes. Place holds before running cleanup. To pause
the worker, switch off `RunDaily`. Leave the current readers and schema in
place after redaction. A downgrade cannot restore deleted data. Before any
schema rollback, stop writers, rehearse on a copy and verify issued codes
remain unavailable. Reapply due cleanup after a backup restore.

## Logs and other copies

The engine Serilog host filter excludes structured checkout and admin order/code
request events, query strings and sensitive fields. The worker reports counts
without exception bodies. Existing checkout totals remain independently opt-in.
Custom loggers and reverse proxies need equivalent exclusions. For nginx, omit
`$request`, `$request_uri`, `$args` and referrers. Use a fixed route label or
disable access logging for checkout, order, code and token routes. Even `$uri`
can include identifiers. Keep request and response bodies, cookies, tracing
payloads and EF sensitive-data logging disabled. Verify with a synthetic order.

Review historical logs, backups, payment-provider records, sent mail and support
mailboxes separately. Database cleanup cannot remove those copies.
