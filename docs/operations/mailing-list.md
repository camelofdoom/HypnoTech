# Mailing list setup

The engine supports one checkout list per host. Configure the same scope and
wording on the public site and Admin. Keep staging on a separate database and
use synthetic mailboxes. A stock upgrade enables no routes, forms or mail.

## Registration

Use the Common persistence provider and `HypnoTech.Common.Emails` in both
hosts. MongoDB creates `mailingListSubscribers` on first use. For PostgreSQL
and SQL Server, call `modelBuilder.AddHypnoTechMailingLists()` in both contexts
and apply an additive migration from the host that owns the schema. The demo
includes [PostgreSQL](../../examples/HypnoTech.Demo.Admin/Persistence/PostgreSql/Migrations)
and [SQL Server](../../examples/HypnoTech.Demo.Admin/Persistence/SqlServer/Migrations)
examples.

```csharp
services.AddMailingList("lantern", "news", new Uri("https://example.test"),
    "Email me occasional release and artist news from Lantern House. I can unsubscribe at any time.");
```

Map `endpoints.MapMailingListUnsubscribe()` on the public host using
`HypnoTech.Common.Emails.MailingLists`. Keep this HTTPS origin and route
stable. A preview of the email link opens a form. Only submitting that form
deletes the subscription. The token identifies one subscription and should be
treated as confidential. Exclude query strings and form bodies from proxy and
application logs. Use the engine's `ExcludeSensitiveRequests` filter with Serilog.

For optional Admin controls, chain `.AddMailingListManagement()` onto the
existing `AddCms(...)` call. Grant the `mailinglists` role to the people who
manage the list. Settings → Mailing lists shows membership, the UTC opt-in
time and the exact wording. Search and downloads use protected forms. CSV
contains email only. Addresses that could start spreadsheet formulas have an
apostrophe prefix. Protect downloaded copies and delete them after use.

## Checkout and updates

[Phase 3](../v1.4-retention-and-mailing-lists-plan.md#phase-3--paid-checkout-and-label-updates)
will connect the checkbox. Call `SubscribeFromPaidCheckoutAsync` from the
verified payment handler with the checkout address, explicit choice, UTC time
and wording saved for that session. It accepts only the configured wording.
Consume that choice once. Replaying a processed payment after removal could
otherwise enrol someone again. A repeated purchase during membership preserves
the original consent and link. There is no signup email.

For each update call `MailingListService.SendUpdateAsync` with the subscriber's
token, subject, message and cancellation token. It looks up the current address,
returns false if the entry has gone, and appends a personalised unsubscribe URL.
Use a clear sender identity. The default plain-text sender uses the existing SMTP
settings and requires email delivery to be enabled. Tests can register their own
`IMailingListSender`. Order emails use the existing transactional service.
The engine has no campaign editor or bulk delivery worker.

## Removal and rollback

Setting `acceptSignups: false` stops new entries. Keep the public route available
for existing links. An unsubscribe deletes the entire list entry, including the
address and consent details. A later opt-in gets a new token. No suppression
history is kept. Never repopulate from historical orders or a stale export.
Before using a restored backup, reconcile withdrawals or keep sending paused.

For a broader erasure request check order records, mailboxes, exports and backups
separately. Removing a subscriber leaves order fulfilment and receipts alone.
To roll back, stop enrolment and sends, retain the unsubscribe endpoint and
keep the additive table. Reverting the migration drops the list.
