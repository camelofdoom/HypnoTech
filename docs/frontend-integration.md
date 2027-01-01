# Integrating HypnoTech frontend features

HypnoTech's frontend is server-rendered ASP.NET Core MVC with optional partial-page
navigation. Direct requests still return complete HTML, while opted-in internal links
replace only the changing Razor content. Persistent UI such as an audio player or
basket can therefore remain mounted and keep its state between pages.

Lantern House is the executable reference host in
[`examples/HypnoTech.Demo.Website`](../examples/HypnoTech.Demo.Website).

## Register the frontend modules

Register the core frontend and whichever feature modules the host uses:

```csharp
services.AddHttpContextAccessor();
services.UseHypnoTech(Environment);
services.AddMvc();
services.AddMediaFrontend<DemoAudioTrackEnrichmentService>(Configuration);
services.AddEcommerce(Configuration);

services.UseMongoDbForCommon(Configuration);
services.UseMongoDbForEcommerce(Configuration);
services.UseMongoDbForMedia(Configuration);
```

Complete middleware setup with:

```csharp
app.ConfigureHypnoTech(Environment, Configuration);
```

Add the tag helpers used by Razor views:

```razor
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
@addTagHelper *, HypnoTech.Frontend
@addTagHelper *, HypnoTech.Media.Frontend
@addTagHelper *, HypnoTech.Ecommerce.Frontend
```

## Include the platform scripts

Place the script tag helper near the end of the layout, before host JavaScript that
uses platform globals such as `events`, `ko`, `CartViewModel` or `PlayerViewModel`:

```razor
<hypnotech-scripts site-name="Lantern House"></hypnotech-scripts>
<script src="~/js/site.js" asp-append-version="true"></script>
```

Render one antiforgery token in the full-document layout so the platform Ajax helper
can protect Ecommerce calculation posts and any host POST endpoints that use it:

```razor
@Html.AntiForgeryToken()
```

The helper adds the token automatically when it is present. Keep the token outside
`#content` so it remains available across partial-page navigation.

The engine serves pinned, self-hosted browser assets from its static-web-asset
projects. A consuming application does not need a CDN, npm install or Node.js runtime.

The authored engine sources are compiled into separate committed bundles:

| Authored source | Runtime bundle |
| --- | --- |
| `HypnoTech.Frontend.Frontend/js` (router, events, Ajax and utilities) | `hypnotech.frontend(.min).js` |
| `HypnoTech.Media.Frontend.Frontend/js/player.js` | `hypnotech.media(.min).js` |
| `HypnoTech.Ecommerce.Frontend.Frontend/js` (cart and checkout) | `hypnotech.ecommerce(.min).js` |

`<hypnotech-scripts>` emits these engine bundles. Host JavaScript should contain only
site-specific behavior and page scripts; it must not copy `PlayerViewModel`,
`CartViewModel`, the router or the shared event bus. Lantern House keeps those authored
assets in `examples/HypnoTech.Demo.Website.Frontend`; the root build emits committed
development and minified files, and `<site-styles>` / `<site-scripts>` select the right
versions for the current environment. The production sites follow the same source and
generated-output pattern.

Keep CMS editing concerns out of the public website's dependency graph. Shared model
projects can contain model types and BSON mappings, but fluent `FormClassMapping`
registrations belong to the Admin host. The public website should use its own focused
read repositories over `HypnoTech.MongoDb`, as Lantern House and the production sites
do, rather than referencing `HypnoTech.Cms` or `HypnoTech.Cms.MongoDb`.

This is also an asset boundary: `<hypnotech-scripts>` automatically emits bundles from
referenced HypnoTech static-web-asset projects. A public site that references the CMS
web project can therefore expose its admin runtime and execute TinyMCE-dependent code.
Do not filter around that dependency; remove it from the public host.

## Partial-page navigation

Partial navigation is progressive enhancement. A normal link remains a valid URL and
a direct request or disabled JavaScript receives a full document.

### Controller contract

Derive navigable controllers from `SpaController` and return `AjaxPartialView`:

```csharp
public sealed class ArticlesController : SpaController
{
    private readonly IArticleRepository _articles;

    public ArticlesController(IArticleRepository articles) => _articles = articles;

    public IActionResult Index() =>
        AjaxPartialView(_articles.GetAll().ToList());
}
```

Without `X-Partial-Request`, `AjaxPartialView` delegates to the normal MVC `View` and
renders the layout. With that request header it renders the requested Razor view and
returns JSON containing:

```json
{
  "html": "<section>...</section>",
  "title": "Stories",
  "script": null,
  "description": "Page description",
  "canonicalUrl": "https://example.test/articles"
}
```

Both representations include `X-Partial-Request` in `Vary`. Partial JSON preserves Razor
whitespace, uses `Cache-Control: no-store` and retains the HTTP status, including 404
and 500. The server handles routing, authorization and rendering.

### Layout contract

Existing hosts can keep their five-field response and this layout:

```razor
<meta name="Description" content="@ViewData["Description"]" />
<link rel="canonical" href="..." />
<title>@ViewData["Title"] - Lantern House</title>

<main id="main">
    <div id="content">
        @RenderBody()
    </div>
</main>

<hypnotech-scripts site-name="Lantern House"></hypnotech-scripts>
```

The scripts tag helper emits the hidden `site-name` and `page-script` values. The legacy
router path appends the site name and can recreate missing canonical and description
elements. The description selector accepts either capitalisation.

Put only replaceable page content inside `#content`. Site navigation, persistent
drawers, dialogs, players and counters belong outside it.

### Opt in to shared page metadata

Use `HypnoTech.Frontend.Startup` and `HypnoTech.Frontend.Metadata`. Register the
resolver alongside `UseHypnoTech` and set `CanonicalUrl` in public host configuration.

```csharp
services.AddPageMetadata(options =>
{
    options.SiteName = "Lantern House";
    options.Defaults = new PageMetadata { Description = "An independent arts venue." };
});
```

In the layout, replace the title, description, canonical and any other tags the helper
will own with a single `<hypnotech-metadata />` inside `<head>`. Keep the script helper,
icons, styles and other host-owned elements. Add `@using HypnoTech.Frontend.Metadata`
to `_ViewImports.cshtml`. Supply values in the action or page view. A partial view
skips the layout and `_ViewStart`, so put shared defaults in registration.

```razor
@{
    ViewData["Title"] = Model.Name;
    ViewData[PageMetadata.GeneratedKey] = new PageMetadata
    {
        Description = Model.Description,
        CanonicalUrl = Url.Action("Details", "Shop", new { slug = Model.Slug }),
        OpenGraphType = "product",
        Image = new SocialImage(Model.ImagePath, Model.Name)
    };
    ViewData[nameof(PageMetadata)] = new PageMetadata { IncludeSiteName = false };
}
```

The resolver takes the first supplied **field** from the page override, generated
metadata, existing `ViewData` keys (`Title`, `Description`, `CanonicalUrl`, `Image`) and
site defaults, in that order. Null inherits. Empty optional text, a `SocialImage` with
an empty URL or an empty collection clears an inherited value. A blank title falls
back to the site name. Descriptions become plain text. The default title policy adds
`TitleSeparator` and the brand only once if the result fits `TitleTarget` (50 Unicode
text elements). It logs the length above `TitleWarningThreshold` (55). Long names
remain intact. These settings express editorial preferences.

Use `Alternates` for language-to-URL pairs, `Robots` for directives and `Card` for
the Twitter card type. Supply named JSON objects or dictionaries in `JsonLd`. The
helper preserves keys such as `@id` and escapes script delimiters. Only include public
facts visible on the page. See the [demo product](../examples/HypnoTech.Demo.Website/Views/Shop/Details.cshtml).

The partial response adds `metadata` with the final title, description, canonical URL,
robots, alternates, Open Graph, Twitter and JSON-LD. Keep supplying the unbranded
`ViewData["Title"]` for the original top-level `title`. The updated browser bundle
replaces elements marked `data-hypnotech-meta` and accepts older five-field replies.
Deploy the updated bundles with the layout and registration. To roll back, restore
the previous layout and remove `AddPageMetadata`. No stored data changes are needed.

### Public URL settings

- Set `CanonicalUrl` to the public HTTP(S) origin, for example `https://example.test`.
  Validation runs when `PublicUrls` is first resolved. Credentials, paths beyond the
  root, queries and fragments are invalid. Add trusted canonical origins explicitly
  through `AdditionalCanonicalOrigins`. A differing `HostURL` origin produces a
  warning. Keep `HostURL` configured for operational links and payment callbacks.
  The separately stored CMS `MainSite.Url` is used for API and email links. Check it
  when changing domains. Rendering metadata performs no CMS lookup.
- Prefer a route generated with `Url.Action`. An unapproved page override falls back
  to the generated route. Without a route, `PublicUrls.Canonical` uses the request path
  and path base on the configured origin. It ignores the request host, fragments and
  all query parameters by default. Allow only public content keys in `QueryKeys`.
  Validate archive bounds in the action, return 404 for missing pages and set
  `PageNumber` explicitly. Page one has no query parameter.
- For an option link, call `PublicUrls.Absolute` with a host-generated route including
  the validated option. It preserves case and query values. The demo preselects
  that option while keeping the base product canonical. Absolute media links can
  use external HTTP(S) origins. Only supply trusted media and alternate URLs.
- The built-in Checkout controller sends no-store responses. The helper emits a
  title and `noindex` for checkout and HTTP errors, omitting canonical, social
  and structured data. For a custom transaction page set `ViewData["Checkout"] = true`,
  apply no-store and use a generic title without transaction identifiers.

For stable slugs, redirects, sitemap providers and robots settings, see
[Public URLs and discovery](public-routes-and-discovery.md).

### Opt links in

Add `data-navigo` to same-origin links whose target controller follows the contract:

```razor
<a asp-controller="Articles" asp-action="Index" data-navigo>Stories</a>
<a href="/articles/@article.Slug" data-navigo>@article.Title</a>
```

After a successful request the engine updates browser history, `#content`, title,
canonical URL and description, refreshes newly inserted `data-navigo` links, executes
the page script if present, scrolls to the top and publishes `page-loaded`.

Do not add `data-navigo` to external links, downloads, hash-only controls, form
submissions, or routes that intentionally need a new document. Lantern House leaves
checkout outside partial navigation because checkout owns a separate full-page flow.
Its controller therefore remains a normal MVC controller and the basket's checkout
link deliberately has no `data-navigo` attribute.

## Persistent audio player

Register Media frontend services, render the player outside `#content`, and bind it
with the tag helper:

```razor
<aside id="audio-player" class="persistent-player">
    <audio id="audio-element"
           data-bind="attr: { src: currentTrack().path }"></audio>
    <button type="button" data-bind="click: play, visible: !playing()">Play</button>
    <button type="button" data-bind="click: pause, visible: playing">Pause</button>
    <div data-bind="foreach: tracks">
        <button type="button" data-bind="click: $parent.selectTrack">
            <span data-bind="text: title"></span>
        </button>
    </div>
</aside>

<hypnotech-player-config player-element-id="audio-player" />
```

The tag helper gets the CMS-managed playlist through `IAudioTrackService`, constructs
`PlayerViewModel`, and applies Knockout bindings to the supplied element. The actual
markup and styling remain host-controlled.

Any page can launch a track through the shared event bus:

```html
<button type="button" data-play-track-id="@track.Id">Play</button>
```

```javascript
document.addEventListener("click", event => {
    const trigger = event.target.closest("[data-play-track-id]");
    if (!trigger) return;

    events.trigger("player:playTrack", trigger.dataset.playTrackId);
    openPlayerDrawer();
});
```

The player subscribes to `player:playTrack`, selects the matching CMS track and starts
it. Page code does not need a reference to the player view model. Because the audio
element lives outside `#content`, its playback and position survive partial navigation.

## Persistent basket and cart fallback

Render both the counter and the primary basket UI outside `#content`, then configure
the cart once in the layout. The link retains a real `/Cart` fallback, but host
JavaScript prevents its normal navigation when enhanced behavior is available and
opens the drawer instead:

```razor
<a asp-controller="Cart" asp-action="Index" id="cart-counter"
   aria-expanded="false" aria-controls="basket-drawer">
    Basket <span data-bind="text: count">0</span>
</a>

<aside id="basket-drawer" aria-hidden="true">
    <div id="cart">
        <partial name="_CalculationError" />
        <!-- ko ifnot: calculationError -->
        <p data-bind="visible: items().length === 0">Your basket is empty.</p>
        <div data-bind="foreach: items">
            <strong data-bind="text: displayName"></strong>
            <span data-bind="text: formattedRowPrice"></span>
            <button type="button" data-bind="click: $parent.removeItem">Remove</button>
        </div>
        <strong data-bind="text: formattedSubtotal"></strong>
        <a asp-controller="Checkout" asp-action="Index">Checkout</a>
        <button type="button" data-bind="click: clearCart">Clear basket</button>
        <!-- /ko -->
    </div>
</aside>

<hypnotech-cart-config
    cart-element-id="cart"
    cart-counter-element-id="cart-counter"
    cookie-name="my-site-cart" />
```

Keep the checkout link free of `data-navigo`: checkout is an intentional fresh-document
boundary. Synchronize `aria-expanded` and `aria-hidden` when the host opens or closes
the drawer. Lantern House also opens the basket after `cart:addItem` on wider screens,
closes it on `cart:emptied`, and makes its player and basket drawers mutually exclusive.

### Recovering from failed basket and delivery requests

Update the Frontend and Ecommerce scripts together. Failed price requests stay on
the current page. An empty basket needs no request. For a custom layout, include
the shared [retry partial](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Views/Shared/_CalculationError.cshtml)
inside each bound basket and checkout. The host controls placement and styling.
Keep the retry button outside any block hidden when the basket has no loaded items.

- Both view models expose `calculationError`, `calculating` and `retryCalculation`. Hide stale
  prices, the empty message and checkout links while `calculationError()` has text.
- Checkout keeps the address and blocks payment until the calculation succeeds. Show
  the ordinary delivery warning only for `deliveryUnavailable() && !calculationError()`.
  Retry recalculates the current basket with the requested delivery method.
  It never starts payment. Bind payment errors to `paymentError`.
- The public `ajax.get`, `ajax.post` and `ajax.postWithFiles` helpers accept an
  optional final failure callback after the data argument. It replaces the
  default redirect and receives the jQuery failure arguments, including aborts.
  Adding `.fail()` to the returned request alone leaves the default handler active.
  Unhandled failures go to `/Error/500` unless aborted, rejected with HTTP 400 or
  already on an error route.

### Checkout

The [example checkout](../examples/HypnoTech.Demo.Website/Views/Checkout/Index.cshtml)
uses one delivery form. Render the `payWithPaypal` and `payWithStripe` buttons
according to `CheckoutViewModel.PaypalEnabled` and `StripeEnabled`. Keep the
antiforgery input and the `hypnotech-checkout-config` tag helper. For Stripe, add
a `#stripe-checkout` container and use `editDelivery` to destroy the embedded
form before the customer edits the order. Stripe.js loads directly from Stripe
only on selection. See [sandbox setup](../examples/README.md#try-stripe-in-the-sandbox)
for return URLs, notifications and the content security policy.

Bind the delivery selector to `deliveryOptions` and `specialDelivery`. Show
it when `showPostage` is true. Each option includes the calculated postage.
Use `formattedPostage` for standard postage and `formattedTrackingSurcharge`
for the upgrade when selected. The server includes the upgrade in
`formattedTotal`. See the [regional rate example](../examples/README.md#postage-profiles).

Product controls publish an item summary; the engine writes its configured cart cookie
and publishes `cart:updated`:

```javascript
events.trigger("cart:addItem", {
    merchId: button.dataset.merchId,
    optionId: optionSelect?.value || ""
});
```

If the host retains a full `/Cart` fallback page, give its root a different ID and set
a page script name in the Razor view:

```razor
@{
    ViewData["Script"] = "siteCart";
}
<section id="cart-page" data-bind="foreach: items">...</section>
```

Define that named script in a JavaScript file loaded by the persistent layout, not an
inline script inside replaceable HTML:

```javascript
window.siteCart = {
    execute: function () {
        const element = document.getElementById("cart-page");
        if (!element || ko.dataFor(element)) return;

        window.cartModel = window.cartModel || new CartViewModel();
        ko.applyBindings(window.cartModel, element);
        events.trigger("cart:updated");
    }
};
```

The fallback uses the existing persistent `window.cartModel`, so the drawer and page
show the same state. The same function runs on an initial full cart page and after
partial navigation; the binding check prevents applying Knockout twice.

## Optional server-side Stripe checkout counts

Set `Ecommerce:LogCheckoutMetrics` to `true` in the website configuration before
calling `AddEcommerce`. Restart the website to change this setting. The default is
off. This uses the built-in checkout and Stripe services and needs no browser
listener, new cookie, database migration or analytics provider.

The application logger receives a structured Information entry per active mode
every 15 minutes and on graceful shutdown. For example, a test interval might show

```text
Stripe checkout Test: requests 10, started 6, paid 4, expired 1, closed early 1, failed 0
```

| Field | What one count means |
| --- | --- |
| Requests | A checkout model prepared with Stripe enabled. Refreshes, retries and automated requests can add to this count. |
| Started | A new Stripe order saved. Resuming the same session adds nothing. |
| Paid | An order transitioned to complete after verified payment, even if the receipt never opened. |
| Expired | An unpaid session reached expiry. This is an estimate of payment abandonment. |
| ClosedEarly | A session was expired early, for example to change the delivery address. |
| Failed | An asynchronous payment failed. A declined attempt that can still be retried is not terminal. |

Configure signed events for `checkout.session.completed`, `checkout.session.expired`,
`checkout.session.async_payment_succeeded` and `checkout.session.async_payment_failed`.
A custom order repository must implement `TryCancelOrderAsync` to count cancellations
only when its atomic update changes a pending order. The default implementation
calls the existing cancellation method and reports no confirmed transition.

Filter the application log by `HypnoTech.Ecommerce.Frontend.HostedServices.CheckoutMetrics`
and sum fields separately for Test and Live across instances. The built-in MongoDB
warning sink excludes Information entries. Keep this category in a local log sink.
The counters contain no request, visitor, product or order identifiers. They
cannot reveal who returned, which basket was left behind, or whether a later
order came from the same person. Starts and outcomes can fall in different
intervals. A crash can lose unflushed counts. Reconcile sales against orders.

## Optional browser events

Load the v1.3 Frontend bundle and register listeners once in a persistent site script,
after the shared bundles and before document ready. Add the Ecommerce bundle for the
basket and checkout. Each callback receives **zero arguments**. For example, a host
can translate a new name to one already used by its funnel.

```javascript
events.on("cart:itemAdded", () => record("Added to basket"));
events.on("checkout:completed", () => record("Purchase complete"));
```

Here `record` belongs to the site. HypnoTech installs no analytics provider, creates
no analytics cookies and queues no tracking requests. `events.notify` calls a snapshot
of the listeners in registration order, isolates exceptions and catches rejected promises.
It does not wait for a network response before a redirect. Existing `events.trigger`
commands keep their original arguments, timing and error handling.

| Notification | Counting rule |
| --- | --- |
| `page:viewed` | After the initial page script, then after each winning partial update has applied its head, content, script and legacy `page-loaded` handlers. |
| `product:viewed` | Immediately after the page view if `#content` contains an element with `data-hypnotech-product`. Mark the detail article only. Selecting an option in place leaves the view count unchanged. |
| `cart:itemAdded`, `cart:itemRemoved` | Once per shopper action after the changed quantity is written and read back, before `cart:updated`. Includes direct `cart:addItem`, quantity controls, line removal, unavailable-item removal and manual clear. Repricing, promotional refreshes, unchanged writes and `cart:clear` receipt cleanup are silent. |
| `checkout:started` | Once per checkout view model when the first successful calculation includes items and no unavailable lines. Country, delivery and discount changes do not restart it. |
| `checkout:paymentStarted` | Each successful Stripe mount or PayPal handoff. Going back to delivery and reopening payment counts another attempt. |
| `checkout:paymentFailed` | A rejected submission, HTTP payment error or Stripe setup failure. Local validation, aborted requests, status zero and leaving are excluded. A rejection can mean a stale price. Private declines inside a provider iframe are outside this signal. |
| `checkout:cancelled` | A verified return for an order stored as cancelled. This can include expiration. It does not establish the buyer’s intent. |
| `checkout:completed` | A verified paid return as described below. A webhook by itself produces no browser event. |

A reload creates a fresh document and can count another page view and checkout start.
Restoring the existing document from the back-forward cache adds neither. A new winning
history navigation counts normally. Estimate abandonment from missing later steps within
the site's funnel window. Closing a tab or editing delivery never signals cancellation.

### Return pages

Place `<hypnotech-checkout-event />` in the `Scripts` section after the shared bundles
on full-document StripeReturn, Complete and Cancelled views. Keep receipt and basket
logic independent of the helper. It emits at most one fixed notification script per
request, after the document's page view, using the built-in checkout service.

- Stripe requires the protected pending session to match a stored COMPLETE or SHIPPED
  order. The server switches the existing cookie to receipt access only. Pending,
  retry and public status responses stay silent. A later confirmed return can count.
  Sequential refreshes remain silent across servers sharing data protection keys and
  order storage. Simultaneous requests with the original cookie or a replay can duplicate
  an event. There is no timer or process-local deduplication cache.
- PayPal requires a completed sale and the request that first completes the stored
  order. A repeated execution or lookup of an existing receipt cannot count again.
  For cancellation the helper checks the protected payment in TempData against the
  cancelled order, then consumes it. A URL alone is insufficient.

Browser counts are estimates. A customer can leave before returning or block scripts.
Keep revenue reconciliation, emails and fulfilment on the server. When adopting these
events, preserve existing provider names and remove equivalent observers in the same
deployment. Check the provider's automatic URL and referrer collection separately.
Never forward checkout fields, identifiers, raw URLs or command arguments. For a
local example see [Lantern House](../examples/README.md#inspect-browser-events-locally).

## Code that survives content replacement

Direct listeners attached to elements inside `#content` disappear when the router
replaces that content. Use one of these patterns:

1. Event delegation from `document` or another persistent ancestor for simple click
   behavior.
2. A named `ViewData["Script"]` object with an `execute` method for page initialization.
3. A listener on the shared `page-loaded` event for site-wide post-navigation work.

Delegation is a good fit for product, video and track buttons:

```javascript
document.addEventListener("click", event => {
    const video = event.target.closest("[data-video-id]");
    if (video) openVideo(video.dataset.videoId);
});

events.on("page-loaded", () => closeMobileNavigation());
```

Keep persistent dialogs such as a YouTube lightbox outside `#content`, then use
delegation so buttons on newly rendered Media pages can open it.

## Failure and accessibility behavior

The router ignores superseded responses and failures, follows same-origin redirects
with history replacement and can render valid 404 and 500 partials. A network failure
or an unusable reply triggers a full navigation. Preserve real `href` values so that fallback,
open-in-new-tab, crawlers and keyboard navigation all work.

Host UI is still responsible for accessible controls: use actual buttons for actions,
keep `aria-expanded` and `aria-hidden` synchronized on drawers, provide audio control
labels, restore sensible focus behavior, and give dialogs a labelled heading and close
control.

## Verification checklist

1. Request a route normally and confirm a complete HTML document is returned.
2. Request it with `X-Partial-Request` and verify the five fields plus `metadata` when
   enabled. Compare the managed head with a direct load with JavaScript disabled.
3. Use a `data-navigo` link and confirm the URL, history, title and metadata update.
4. Use Back and Forward and confirm the expected page renders.
5. Start audio, navigate between several pages and confirm playback does not restart.
6. Launch a track from a page-level button and confirm the persistent player selects it.
7. Navigate to a product and Media page more than once; confirm delegated controls do
   not duplicate handlers.
8. Open the basket drawer and confirm items, removal, clearing and totals update; load
   `/Cart` directly and confirm the fallback page binds to the same model.
9. Confirm checkout, downloads and external URLs still perform normal navigation.
10. Repeat the primary journey at a narrow viewport and with keyboard controls.
