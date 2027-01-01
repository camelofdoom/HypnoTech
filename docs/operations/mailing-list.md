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
examples. EF ecommerce hosts also need the nullable orders column
`MailingListConsent` before upgrading either host, even with signups off.
MongoDB uses an optional `mailingListConsent` field. Upgrade both MongoDB
readers before enabling writes.

```csharp
services.AddMailingList("lantern", "news", new Uri("https://example.test"),
    "Email me occasional release and artist news from Lantern House. I can unsubscribe at any time.");
```

On the public site, import `HypnoTech.Ecommerce.Frontend.Startup` and
`HypnoTech.Common.Emails.MailingLists`. In service configuration enable the
checkout offer with a local link to your own privacy notice.

```csharp
services.AddCheckoutMailingList("/privacy");
```

In the Stripe section immediately before the payment button, include the
[shared partial](../../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Views/Shared/_MailingListSignup.cshtml).
Use the matching ecommerce JS bundle.

```cshtml
@if (Model.MailingList != null)
{
    <partial name="_MailingListSignup" model="Model.MailingList" />
}
```

Map the public route in the site's endpoint configuration. With the standard
frontend startup helper, use the overload below.

```csharp
app.ConfigureHypnoTech(environment, configuration,
    endpoints => endpoints.MapMailingListUnsubscribe());
```

Keep the HTTPS origin and route stable. A preview of the email link opens a form. Only submitting that form
deletes the subscription. The token identifies one subscription and should be
treated as confidential. Exclude query strings and form bodies from proxy and
application logs. Use the engine's `ExcludeSensitiveRequests` filter with Serilog.

For optional Admin controls, chain `.AddMailingListManagement()` onto the
existing `AddCms(...)` call. Grant the `mailinglists` role to the people who
manage the list. Settings → Mailing lists shows membership, the UTC opt-in
time and the exact wording. Search and downloads use protected forms. CSV
contains email only. Addresses that could start spreadsheet formulas have an
apostrophe prefix. Protect downloaded copies and delete them after use.

## Checkout

Payment through Stripe is the only signup path. The checked box submits a
version derived from the site, list and wording. The server compares it to
the current offer before saving it on the pending order. A changed choice
replaces the session. Stripe's UTC session creation time records the opt-in.
Completion and cancellation clear the version. A signed paid event uses the
checkout email and matching wording to create the subscription. There is no
confirmation email. A repeat purchase preserves the original entry and link.

Switching off signups or changing the wording before payment skips any
outstanding requests for the old version. An absent address or a failed list
write also skips signup. Payments and order mail continue independently.

## Branding and images

Admin renders updates using the same Handlebars conventions as order email.
Put the site's existing `Head.hbs`, `Header.hbs` and `Footer.hbs` partials in
`EmailTemplates/Partials` under the Admin content root. The default layout
uses those partials when present. For more control, add
[`EmailTemplates/MailingList.hbs`](../../examples/HypnoTech.Demo.Admin/EmailTemplates/MailingList.hbs)
and include the templates in the published Admin package. The host can reuse
its own header, colours and footer. A minimal example follows.

```handlebars
<!doctype html>
<html lang="en">
<head><meta charset="utf-8"><title>{{Title}}</title>{{> Head}}</head>
<body>
    {{> Header}}
    <h1>{{Title}}</h1>
    {{{Body}}}
    {{> Footer}}
</body>
</html>
```

`Title` and `Header` use the subject. `LogoImage`, `HeaderBackgroundImage`
and `FooterBackgroundImage` use the configured public origin. Include
`{{{Body}}}` once. The engine supplies the cleaned message and unsubscribe
footer. A test or preview substitutes a placeholder for the personal link.

Admin and Website must share the existing uploads directory. New JPEG and
PNG images are stored under `Images/MailingList` at up to 1200 pixels per side.
Keep files online for as long as readers should see them, including after a
new deployment. Allow the Website origin in the Admin image policy
(`ContentSecurityPolicy:img-src`) for preview. Use public site images and
HTTPS links. Root-relative paths are expanded to the public origin. Scripts,
editor styles and off-site image sources are discarded. No recipient identifier
is added to artwork or release links.

## Sending a small update

1. Go to **Settings → Mailing lists → Write an update**. Enter the subject
   and use the TinyMCE toolbar for headings, emphasis, lists and links.
   **Add Image** uploads a cover at the cursor. Describe it for readers
   who cannot see images. The sender includes a plain-text version with
   descriptions, link destinations and the unsubscribe URL.
2. **Send test to myself** uses the signed-in editor's address from **My Account**.
   The test has a placeholder in place of a working unsubscribe link.
3. **Review before sending** shows the branded HTML and current count. **Edit** returns
   to the draft. **Send to current subscribers** reads the list again and
   sends separate copies with personalised unsubscribe links.

Keep the page open until the result appears. The request sends sequentially
through the existing SMTP settings. Enable email delivery first. The result
counts messages accepted by the sender, memberships skipped after removal,
and failures. There is no delivery queue, history or automatic retry. If a send
is interrupted, resubmitting can send duplicates. Tests can replace
`IMailingListSender` with a local capture. Receipts use the transactional service.

## Unsubscribe page

HypnoTech 1.4 ships a [default Razor view](../../src/Common/HypnoTech.Common.Emails/Views/MailingList/Unsubscribe.cshtml).
A Website can override it by adding `Views/MailingList/Unsubscribe.cshtml` at
the same path. Keep `AddMailingList` and `MapMailingListUnsubscribe` unchanged.
The [demo](../../examples/HypnoTech.Demo.Website/Views/MailingList/Unsubscribe.cshtml)
uses the shared form for the first visit and renders a message after removal.

```cshtml
@model HypnoTech.Common.Emails.MailingLists.UnsubscribeViewModel
@if (Model.Unsubscribed)
{
    <p>You have been unsubscribed.</p>
}
else
{
    <partial name="/Views/MailingList/_UnsubscribeForm.cshtml" model="Model" />
}
```

The example assumes MVC tag helpers in `_ViewImports.cshtml`. The shared
form posts the hidden token and antiforgery field to the existing URL without
the query string. Keep tokens out of metadata, analytics and outbound links.
The success model carries no token. No new controller or database migration
is needed. Removing the override restores the default page.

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
