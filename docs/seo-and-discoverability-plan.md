# HypnoTech v1.3 SEO and discoverability enhancement plan

**Status — [v1.3 release candidate 1](releases/v1.3.0-rc.1.md).** Phases 1–6 are implemented in the engine and Lantern House. Stable package publication and site adoption remain separate steps. The last stable baseline is [HypnoTech 1.2.0](releases/v1.2.0.md).

**Release order** — verify the [candidate packages](nuget-packaging-plan.md) from the v1.3 branch and test consumer compatibility in isolation. After acceptance, prepare the stable 1.3.0 release from verified `main`. Keep the existing site and analytics integration unchanged during assessment.

## What to build first

Start with a single server-owned description of each public page. A visitor opening a product directly, following an internal link or using Back should see the same title, canonical URL and structured data. Then protect published URLs when editors rename content. Use Lantern House to verify each milestone as the engine work progresses.

| Order | Deliverable | Depends on | Demo milestone |
| --- | --- | --- | --- |
| 1 | Frontend metadata, URLs, navigation and HTTP behaviour | Existing MVC and partial-navigation contracts | Adopt on one detail page and verify direct and partial responses |
| 2 | Slug history, redirects, sitemaps and crawler controls | Phase 1 canonical rules | Publish an indexable catalogue without losing old links |
| 3 | Product identity, availability and public pricing | Phase 1 URL generation | Show truthful offers for individual products and variants |
| 4 | Optional merchant markup and XML feeds | Phase 3 offers and Phase 1 rendering | Pilot a feed while preserving existing merchant IDs |
| 5 | Optional CMS SEO editor, diagnostics and image metadata | Phase 1 metadata and Phase 2 slug rules | Let editors review generated values and override exceptions |
| 6 | Provider-neutral browser events | Phase 1 navigation and existing Ecommerce lifecycle | Replace site-specific observation of basket and payment state |

Phases 2 and 3 can proceed in parallel after the URL contract is agreed. Phase 5 can follow Phase 2 independently of merchant feeds. Browser events can be developed and tested separately within v1.3. Keep the existing merchandise forms unchanged by default. Each host opts into individual product and variant controls at startup.

### Ownership

Follow the [module boundaries](architecture.md). Keep public read models independent of CMS assemblies and form registrations.

| Owner | Responsibilities |
| --- | --- |
| Frontend | Resolve page metadata, generate public URLs, render and update the head, handle redirects and publish discovery endpoints |
| CMS and persistence adapters | Opt-in editing, validation, slug history and change timestamps, with provider-neutral read contracts |
| Ecommerce and Media | Supply product, variant, price, delivery and image facts using their own services. Contribute public URLs through optional providers |
| Consuming website | Decide which records are public, route templates, editorial wording, brand, language, supported markets, policies, approved external profiles and analytics provider |
| Music catalogue host | Own artist, album, edition, recording, composition and lyrics relationships, publication rights, catalogue-specific links and original content for search and AI discovery |

Use [Lantern House](../examples/README.md) and synthetic records for engine examples and tests. Keep private site code, data, branding, merchant accounts and tracker IDs outside the engine.

## 1. One page head for direct and partial navigation

### Implementation and compatibility

[Registration and migration](frontend-integration.md#opt-in-to-shared-page-metadata) are opt-in. The [resolver](../src/Frontend/HypnoTech.Frontend/Metadata/PageMetadataResolver.cs) runs after Razor has populated the page values. The [layout helper](../src/Frontend/HypnoTech.Frontend/TagHelpers/HypnoTechMetadataTagHelper.cs) renders them for direct loads. The [partial result](../src/Frontend/HypnoTech.Frontend/Ajax/AjaxPartialViewResult.cs) supplies the same values to the [executor](../src/Frontend/HypnoTech.Frontend/Ajax/AjaxPartialViewResultExecutor.cs) and [router](../src/Frontend/HypnoTech.Frontend.Frontend/js/site.js).

Existing sites retain the five response fields. The shared fixes to status, whitespace, `Vary` and checkout cache headers apply across hosts. The demo validates product options and archive pages on its existing routes. No new CMS dependency, repository changes, storage migration or payment provider changes are required. To disable the feature, restore the host's previous layout and remove the metadata registration.

### Phase 1 checklist

- [x] Introduce an opt-in `PageMetadata` model, a resolver and a `<hypnotech-metadata>` Razor tag helper. Resolve after the view has supplied its values. Use explicit page overrides first, generated host values second and site defaults last. Distinguish an omitted value from an intentional suppression.
- [x] Support the final title, plain-text description, canonical, robots directives, language alternatives, Open Graph, social cards, absolute image URL, alt text and dimensions. Support multiple JSON-LD objects per page. Keep object construction in the owning module or host. Use an HTML-safe JSON serializer that preserves schema keys, including `@context` and `@id`. Never insert arbitrary CMS-provided head HTML.
- [x] Apply a configurable title policy once on the server. Offer an editorial preset targeting 50 characters and warning above 55, counting separators and branding. Prefer specific names and distinguishing formats, drop optional branding first and never automatically truncate names. These are host preferences. [Google's title guidance](https://developers.google.com/search/docs/appearance/title-link) describes display-width constraints.
- [x] Render the complete head in initial HTML. Add a structured metadata object to the partial response alongside the five [existing fields](frontend-integration.md#controller-contract). Preserve legacy title semantics and `ViewData` fallback for hosts without the new helper. Avoid duplicate head tags during adoption.
- [x] Have the router reconcile only engine-managed elements. Create missing tags, update changed values and remove obsolete alternates, images, robots directives and JSON-LD. Preserve unrelated head content, persistent player and basket. Keep the previous behaviour for old responses. Ignore superseded requests, including late failures, before updating content, running scripts or publishing events.
- [x] Preserve significant whitespace in partial HTML and the actual response status. Keep partial responses `no-store`. Ensure caches distinguish full HTML from partial JSON by merging `X-Partial-Request` into `Vary` on negotiable responses. Handle redirects to a new canonical path consistently in browser history. Fall back to a full navigation if the response cannot be safely applied.

### Public URL policy

Use a host-configured, validated public origin and route generation for absolute links. Document how `CanonicalUrl`, `HostURL` and CMS public base settings relate. Warn about conflicting public origins. Preserve separate operational URLs for payments, mail and callbacks. Never infer the public origin from an untrusted request host.

Prefer an explicit approved canonical, then the resolved content route and its allowed parameters. Preserve case-sensitive values, encode once and drop fragments. Share this policy across the head, social URLs, sitemap and merchant links. Keep a selectable variant landing URL distinct from the product canonical. See [canonical consolidation](https://developers.google.com/search/docs/crawling-indexing/consolidate-duplicate-urls).

| Request or state | Expected behaviour |
| --- | --- |
| `/shop/print?utm_source=mail&gclid=123` | Canonical path is `/shop/print`. Unknown and tracking parameters are dropped by default |
| `/shop/print?option=AbC123` | Retain the option in the offer link and preselect it. Use the base canonical for a single-page group |
| First and later archive pages | Omit `?page=1`, retain validated `?page=2` and return 404 for nonexistent pages |
| Checkout, payment returns and receipts | Suppress canonical and social URLs. Apply `noindex` and preserve or extend existing no-store coverage. Exclude transaction data from metadata and diagnostics |
| Missing page or server error | Preserve 404 or 500. Remove the previous page's offer and indexing metadata |

**Acceptance** — compare direct HTML with the final DOM after detail → listing → missing page → Back → Forward. Test two requests completing out of order, missing head elements, old and new response formats, Unicode, embedded closing script tags and multiline content. Verify a direct request with JavaScript disabled. Confirm one final title, no duplicate suffix, correct status and no stale structured data.

### Phase 1 verification

- [Resolver and Razor tests](../tests/HypnoTech.Demo.IntegrationTests/PageMetadataTests.cs) cover origin validation, overrides, suppression, title length, Unicode and HTML-safe JSON-LD.
- [Legacy contracts](../tests/HypnoTech.Demo.IntegrationTests/FrontendAsyncTests.cs) and [real HTTP tests](../tests/HypnoTech.Demo.IntegrationTests/DemoExampleTests.cs) cover header negotiation, cache semantics, checkout, invalid pages and preserved error statuses.
- [Browser journeys](../tests/HypnoTech.Demo.EndToEndTests/MetadataNavigationTests.cs) compare the managed head with JavaScript-disabled HTML, exercise history and redirects, simulate stale responses and verify the legacy layout and full-load fallback.
- Local verification passed with `npm run build:frontend`, `npm run check:frontend`, `./tests/run-solution-tests.sh` (Release build and 254 tests including 25 Chromium journeys), `PLAYWRIGHT_BROWSER=firefox dotnet test tests/HypnoTech.Demo.EndToEndTests -c Release --no-build` (25 journeys) and `git diff --check`.
- WebKit needs its supported Ubuntu CI environment because the local Fedora host lacks compatible libraries. External package adoption and live search indexing remain separate release and host checks.

## 2. Keep published URLs stable and discoverable

### Choosing the right level of URL management

For most long-lived pages, keep the original slug. Use `GenerateOnce()` where the host already guarantees uniqueness. Choose managed routes when duplicate names, old links, imports or intentional renames need coordination. A normal title edit keeps the public path in either case. See the [route and discovery guide](public-routes-and-discovery.md) for registration, dry runs, limitations, recovery and rollback.

### Slugs and redirects

[GenerateSlug](../src/Common/HypnoTech.Common/Extensions/StringExtensions.cs) strips characters and truncates at 60 characters. [Merchandise](../src/Ecommerce/HypnoTech.Ecommerce/Startup/StartupBuilderExtensions.cs) and [gallery](../src/Media/HypnoTech.Media/Startup/StartupExtensions.cs) mappings generate slugs from editable text. Two names can produce the same result.

- [x] Add an opt-in slug policy per route family. Preserve existing slugs on ordinary edits. Allow reviewed manual changes and optional regeneration. Reject empty or reserved paths and resolve generated collisions deterministically, including concurrent saves. Enforce uniqueness across current paths and aliases within each host, route and language scope.
- [x] Record previous paths against permanent content IDs. Resolve old URLs directly to the current published route with a single 301 for GET and HEAD. Prevent loops, external targets and alias reuse. Let hosts report dependent changes such as a parent rename affecting many child URLs. Support importers and bulk updates as well as CMS saves.
- [x] Provide a dry-run report for conflicting current paths, redirects, missing targets and proposed changes. Keep published URLs intact on upgrade. Plan an optional CMS screen to review and maintain redirects. Define deletion behaviour explicitly. Missing or unpublished records should never redirect to unrelated content.

### Discovery endpoints

- [x] Offer an async `ISitemapProvider` contract. Hosts register public content routes. Optional Ecommerce and Media providers contribute products, non-empty galleries and eligible video pages. Return canonical locations, optional public images and trustworthy modification dates. Introduce the timestamp contract here, even if CMS population comes later.
- [x] Generate escaped [sitemap XML and indexes](https://developers.google.com/search/docs/crawling-indexing/sitemaps/build-sitemap) with [image support](https://developers.google.com/search/docs/crawling-indexing/sitemaps/image-sitemaps), deterministic deduplication, bounded batches and splitting by size and count. Cache separately per public host. Invalidate on publication, slug, visibility and image changes. Omit unknown `lastmod` values.
- [x] Include only indexable, successful canonical pages. Exclude aliases, errors, checkout, APIs, private data, fragments and duplicate option URLs. Support a configurable public `robots.txt` with sitemap discovery and environment-specific rules. Respect existing static files and reverse-proxy ownership. Distinguish crawl controls from [indexing directives](https://developers.google.com/search/docs/crawling-indexing/robots-meta-tag) and access controls. Leave AI crawler preferences to hosts.

**Acceptance** — rename a document twice, then its parent. All old URLs reach the final page in one redirect. Test conflicting slugs, a failed save, deletion, republishing and concurrent edits. Parse a split sitemap and compare entries with public routes. Confirm a preview host cannot advertise the public catalogue or override proxy exclusions.

### Phase 2 compatibility and verification

The existing generated member and generated CMS controller contracts remain available. The fixed-slug option restores one saved record on edit. The managed [CMS writer](../src/Cms/HypnoTech.Cms/Services/CmsRouteWriter.cs) uses the existing repository and permanent IDs. [Route history](../src/Common/HypnoTech.Common.Dal/Routing/PublicRoutes.cs) lives alongside the content, scoped by host, prefix and language. It uses one versioned record per scope, so adoption should include a catalogue size check and a recovery rehearsal. The two content and history writes can fail independently.

- [Provider contracts](../tests/HypnoTech.Persistence.ContractTests/Common/CommonRepositoryProviderContractTests.cs) cover concurrent allocation, conflicts, changes to parent paths, failed saves, retirement and republishing.
- [HTTP checks](../tests/HypnoTech.Demo.IntegrationTests/DiscoveryChecks.cs) exercise approved CMS renames, direct GET and HEAD redirects, invalid targets and agreement between split sitemaps and canonical pages.
- [Discovery tests](../tests/HypnoTech.Demo.IntegrationTests/DiscoveryTests.cs) check byte splitting, escaping, cache refresh, visibility, static files and proxy exclusions. [Admin browser tests](../tests/HypnoTech.Demo.EndToEndTests/AdminContentTests.cs) verify title edits preserve existing URLs.
- `./tests/run-solution-tests.sh` passed the Release build and all 259 tests with zero skips. `git diff --check` passed. Both `dotnet-ef migrations has-pending-model-changes` checks passed. Chromium `AdminContentTests` passed with `DEMO_PROVIDER=PostgreSql` and `DEMO_PROVIDER=SqlServer`, in addition to the default MongoDB run. The CI workflow was parsed and compared with its previous version. Only the macOS smoke matrix entry changed.
- Deployment remains opt-in. The optional redirect maintenance screen is planned alongside editor tooling. No site rollout or external crawler submission has taken place.

## 3. Make products and public offers consistent

[MerchSelection](../src/Ecommerce/HypnoTech.Ecommerce.Models/MerchSelection.cs) resolves a product and its exact option for the storefront, basket, checkout and anonymous catalogue. [Lantern House](../examples/HypnoTech.Demo.Website/Views/Shop/Details.cshtml) demonstrates a reviewed print with two colours and an unreviewed audio edition.

- [x] Expose optional product and variant controls through the fluent admin API. Preserve hidden values across edits. Preserve existing document and option IDs. Keep established merchant identifiers stable when a name, route, price or option order changes. Allow a host-supplied mapping for historical feed IDs.

| Data | Product | Variant |
| --- | --- | --- |
| SKU, GTIN such as EAN or UPC, manufacturer part number | Verified product identifiers | Distinct identifiers for separately sold variants |
| Brand, condition and merchant inclusion | Saved values or explicit host defaults | Inherit applicable values and allow exclusion |
| Availability | Sellable or sold out | Can restrict a sellable parent. A disabled parent blocks every option |
| Regular price | Existing product price | Optional positive GBP override, such as `16.25` |
| Size, colour and image | Existing image and optional shared attributes | Explicit variant attributes and optional replacement image |

- [x] Distinguish an unreviewed legacy record from verified availability. Preserve existing purchasing behaviour on upgrade. Require an explicit catalogue review or host policy before exporting availability. Merchant exclusion must leave an otherwise sellable item purchasable.
- [x] Apply availability consistently to buttons, option selection, basket validation, reward choices, checkout and payment retries. Recheck before starting payment and handle stale baskets visibly. Continue reconciling payments already taken. Quantity tracking, reservations and warehouse management are separate future work.
- [x] Replace new uses of `SetFullUrl` with host route generation. Keep the legacy method for compatibility. Validate an option against its parent and select its price, image and basket value on initial load. Reject invalid option URLs.
- [x] Provide an explicit anonymous catalogue quote for a product, option, destination and time. Reuse [promotion pricing](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Services/PromotionService.cs) and [checkout delivery calculations](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Services/CheckoutService.cs). Exclude the pending shopper's reserved uses, codes, rewards and multi-item savings. Respect real public usage limits, scheduled sales and unconditional one-item delivery discounts.
- [x] Return regular and current price, currency, sale dates when known, availability, standard delivery cost and any reason a quote cannot be published. A missing postage profile must never imply free shipping. Batch catalogue reads and refresh cached quotes when sales start, expire or become unavailable.

**Acceptance** — compare an anonymous product page, single-item checkout and public quote for each fixture. Cover a limited sale with a reserved last use, a code, a quantity discount, a free-delivery threshold, tracked delivery, missing postage and a sold-out option. The same public quote must result with or without a pending checkout cookie.

### Phase 3 adoption

**Existing stores can keep their current forms.** Leave `services.AddEcommerceAdmin(Configuration)` unchanged. The original merchandise inputs stay in their original order. The option editor still asks for the name only. The store can keep its own feed and product markup during the upgrade.

**Admin configuration.** Choose only fields editors can fill in confidently. For example, the [demo admin](../examples/HypnoTech.Demo.Admin/Startup.cs) enables two product controls and three option controls.

```csharp
services.AddEcommerceAdmin(Configuration, fields => fields
    .WithAvailability()
    .WithBarcode()
    .WithVariantAvailability()
    .WithVariantColour()
    .WithVariantPrice());
```

- For a single product checkbox use `WithSoldOut()` in place of `WithAvailability()`. Checked means sold out and unchecked means in stock. Use the three-way selector when editors need to keep a product unreviewed or inherit a site default. The variant **Sold out** checkbox restricts the parent when checked and inherits when cleared.
- [MerchFormOptions](../src/Ecommerce/HypnoTech.Ecommerce/Startup/MerchFormOptions.cs) also offers individual SKU, manufacturer part number, brand, condition, size, colour, merchant listing and variant image fields. Each method accepts a label, for example `WithBarcode("EAN")`. The barcode maps to GTIN as text to preserve leading zeroes. Leave unknown identifiers empty.
- Removing a field from configuration hides it and preserves its saved value. The CMS reads the stored product at save time and matches options by permanent ID. New options start with empty hidden values. The server ignores submitted values for disabled fields. To clear an existing override, enable the relevant field and clear it before hiding it again.

**Storefront configuration.** Configure [CatalogueOptions](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Models/CatalogueOptions.cs) separately in the website. The [demo website](../examples/HypnoTech.Demo.Website/Startup.cs) supplies brand and condition only.

```csharp
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Startup;

// Example for a store that has reviewed its entire catalogue.
services.AddEcommerce(Configuration, catalogue => catalogue
    .WithDefaultBrand("Lantern House")
    .WithDefaultCondition(ProductCondition.New)
    .WithDefaultAvailability(ProductAvailability.InStock)
    .WithDefaultMerchantListing(true));
```

These defaults apply at read time. The last two calls are independent policy decisions. Only enable them if they accurately describe products without saved values. Omit both to keep legacy products purchasable and withhold unreviewed offers from publication. A site may also choose a default of `ProductAvailability.SoldOut`. The storefront, basket, checkout and catalogue quotes honour that decision. Existing sites using `AddEcommerce(Configuration)` have no implicit merchant defaults.

1. Prefer saved variant attributes, then saved product attributes, then the configured defaults. Variant identifiers remain specific to the variant. A sold-out or excluded parent restricts all its options. Merchant exclusion alone leaves purchasing enabled. Custom storefronts reading raw records can call `catalogue.ApplyDefaults(item)` before resolving a selection.
2. Keep product and option IDs when editing. The default merchant ID is the product ID or `productId:optionId`. Register an existing mapping through `services.Configure<CatalogueOptions>` and set `HistoricalMerchantId` to a function of the stored IDs. Return null for new items. Keep this lookup in memory during a batch. Phase 4 owns target-specific validation and feed comparison.
3. Generate links with the host router. The demo accepts `/shop/{slug}?option={optionId}` and keeps the product canonical. The requested option must belong to that product. An omitted option defaults to the first available one. A sold-out deep link shows its status. A stale basket reports `UnavailableItems` so shoppers can remove just those units before payment. Payment starts and retries revalidate the basket. Paid callbacks continue to reconcile the saved order.
4. Inject [ICatalogueQuoteService](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Services/Interfaces/ICatalogueQuoteService.cs) from `AddEcommerce`. Pass a batch of `BasketItemSummary` values, country code, instant and cancellation token to `QuoteAsync`. Each result prices one unit independently in input order. Check `CanPublish` and `PublicationIssue` before using it. A reviewed sold-out result can communicate unavailability. A missing rate returns null delivery. Standard postage excludes tracking.
5. [Catalogue pricing](../src/Ecommerce/HypnoTech.Ecommerce.Frontend/Services/CataloguePricing.cs) shares the basket calculation with product cards. Cards share a promotion snapshot for one request. Quote batches read fresh products, rates and promotions. This avoids a persistent price cache and reflects reservations on the next batch. Only a shopper’s basket or checkout can reclaim its own reservation.

### Phase 3 compatibility and verification

- The fluent overloads are additive. The existing registrations, controller names, routes, roles, validation of original fields, table columns, search, ordering, IDs and storage keys stay in place. The fluent configuration itself adds no migration. [Form tests](../tests/HypnoTech.Demo.IntegrationTests/MerchFormTests.cs) check the original field order and option payload, independent field selection, labels and defaults. [CMS edit tests](../tests/HypnoTech.Demo.IntegrationTests/DemoExampleTests.cs) cover hidden data, reordered variants and newly added options.
- Back up merchandise before enabling edits. MongoDB keeps the existing collections, keys, ObjectIds and optional fields. Upgrade all readers before writing new fields. For EF hosts, apply additive migrations for `merches` and `merches_Options` before deploying the applications. The demo includes PostgreSQL and SQL Server migrations with nullable columns. Other hosts generate their own migrations.
- For rollback, stop catalogue edits and new payments while checking sold-out records and price overrides against the previous application. Keep paid callbacks running. Retain the added SQL columns. Older MongoDB readers may reject unknown fields, so preserve edits and restore compatible merchandise documents before reverting readers. Keep merchant ID mappings and order history intact.
- [Quote checks](../tests/HypnoTech.Demo.IntegrationTests/CatalogueQuoteChecks.cs) compare rendered prices, anonymous quotes and checkout, including a protected pending checkout cookie. [Stripe tests](../tests/HypnoTech.Demo.IntegrationTests/StripeCheckoutTests.cs) use local stubs for sold-out retries and paid callbacks. [Browser coverage](../tests/HypnoTech.Demo.EndToEndTests/AdminContentTests.cs) follows a CMS price edit through a variant link, the basket and removal of unavailable items.
- `./tests/run-solution-tests.sh` passed all 267 tests with zero skips after the fluent API revision, including both pinned MongoDB versions, the relational contracts, local payment stubs and Chromium. The Release build had zero warnings or errors. `npm run check:frontend` and `git diff --check` passed. The earlier Phase 3 `npm run build:frontend` and both `dotnet-ef migrations has-pending-model-changes` checks passed. This revision changed no browser bundles or stored columns.
- Additional Chromium runs of `AdminContentTests` and `MetadataNavigationTests` passed with `DEMO_PROVIDER=PostgreSql` and `DEMO_PROVIDER=SqlServer`. Those classes and `PublicExperienceTests` passed with `PLAYWRIGHT_BROWSER=firefox` on MongoDB. WebKit was outside this local run. No live payment provider, feed submission, site deployment or external package upgrade was involved.

## 4. Generate merchant markup and feeds from one offer

**Implemented in [HypnoTech.Ecommerce.GoogleListings](../src/Ecommerce/HypnoTech.Ecommerce.GoogleListings).** The optional package maps Phase 3 quotes to Google listings. Existing applications keep their CMS forms, storefront, database and routes. This phase adds no stored fields, migrations, scheduled jobs or outbound Google calls.

- [x] Generate [Product and Offer](https://developers.google.com/search/docs/appearance/structured-data/merchant-listing) or [ProductGroup with variants](https://developers.google.com/search/docs/appearance/structured-data/product-variants) through Phase 1 page metadata. Distinct editions with separate product IDs stay separate.
- [x] Generate RSS XML with one row per eligible offer using the [Merchant Center product data specification](https://support.google.com/merchants/answer/7052112?hl=en-GB). Hosts choose the endpoint, seller, destinations, shipping and returns settings.
- [x] Suppress offers for disabled stores, preview origins, unpublished and external-only listings. Publish reviewed sold-out items as unavailable. Report rejected items and collisions privately.
- [x] Compare a candidate catalogue with synthetic historical rows by persistent product and option IDs. Cover changes to offer and group IDs, missing variants, regular and sale prices, stock and shipping.

### Enable either output

Reference the package in the website and register it alongside Phase 1 page metadata and `AddEcommerce`. The [demo startup](../examples/HypnoTech.Demo.Website/Startup.cs) reads both switches from configuration. Both outputs default to off.

```csharp
using HypnoTech.Ecommerce.GoogleListings;
using Microsoft.AspNetCore.Routing;

services.AddGoogleListings(options =>
{
    options.Seller = "Lantern House";
    options.Markets.Add(new("GB", "Standard post"));
    options.ProductPath = (links, item, option) =>
        links.GetPathByAction("Details", "Shop", new { slug = item.Slug, option });

    options.PublishMarkup = true;
    options.ShopPath = "/Shop";
    options.FeedPath = "/merchant.xml";
});
```

- **Page markup** — call `MerchantCatalogue.PageAsync` with the request, loaded product, current instant and request cancellation token. Use its prices for the visible page and pass its JSON-LD node to `PageMetadata.JsonLd`. Keep the existing rendering fallback when the result or markup is absent. See the [product view](../examples/HypnoTech.Demo.Website/Views/Shop/Details.cshtml). The quote service accepts preloaded products through `QuoteProductsAsync`. Existing custom implementations can continue to implement `QuoteAsync`.
- **XML feed** — call `app.UseGoogleMerchantFeed()` before MVC handles the route. Leave `FeedPath` unset to skip it. A configured path accepts GET and HEAD on the canonical origin only. The endpoint serves the current catalogue without a persistent cache. Configure trusted proxy handling before checking scheme and host.
- **Publication policy** — both outputs require Ecommerce to be enabled. Set `StoreOpen` for extra store-wide restrictions and supply `IsPublished` and `ExternalOnly` for site-specific visibility rules. The host still owns access to the underlying pages. Explicit Phase 3 inclusion and known stock are required. Missing or invalid prices, condition, destination rates, landing links, images and malformed GTINs can exclude offers. A checksum cannot confirm that a GTIN belongs to the product.
- **Variants** — return a local product path for a null option and a distinct selected path for each option. Supply genuine size or colour values that distinguish the choices. The demo keeps the parent canonical and opens each selected option without JavaScript. Use `CatalogueOptions.HistoricalMerchantId` and `MerchantOptions.GroupId` to preserve established IDs. Provide stable mappings when source IDs exceed the 50-character limit. Never truncate them.
- **Markets** — quote one public unit per destination at the same instant. Each configured market needs a supported checkout rate and consistent GBP prices. Use `AccountShipping: true` on a market to omit item-level shipping details. Supply `DeliveryDays` only for known handling and transit ranges. Leave `ReturnPolicyLabel` unset for account defaults or use an existing Merchant Center label. Delivery times and return policies remain host decisions.

### Review and switch a feed

1. Run `await catalogue.ReviewAsync(at, cancellationToken)` in a trusted service scope. Review `Issues` before enabling either output. The full review checks duplicate IDs across products and omits collisions from the feed. A detail request checks only the loaded product. No public diagnostics route exists.
2. Save `report.Snapshot()` privately and use `report.Compare(previous)` with historical rows keyed by source product and option IDs. Reconcile differences, open the selected URLs and check images, prices, stock and checkout delivery costs. [Merchant checks](../tests/HypnoTech.Demo.IntegrationTests/MerchantChecks.cs) exercise this workflow with synthetic data, escaped descriptions, distinct editions, renames, size and colour variants, timed sales and sold-out choices. [Browser tests](../tests/HypnoTech.Demo.EndToEndTests/MetadataNavigationTests.cs) compare direct and partial navigation.
3. Keep the old endpoint available during the pilot. After owner approval, switch the existing scheduled source to the verified URL. Keep only one schedule active. To roll back, restore the old URL, unset the candidate `FeedPath` and disable `PublishMarkup` independently if needed. Preserve ID mappings.
4. Consumer owners verify the live domain, crawlable images, product identifiers, account policies and Google diagnostics before submission. The fictional demo uses local assets and must stay out of Merchant Center.

### Phase 4 verification

- `npm run check:frontend`, `git diff --check` and `./tests/run-solution-tests.sh` passed. The Release build produced zero warnings and errors. All 267 tests passed with zero skips, including both MongoDB targets, relational contracts, local payment stubs and Chromium. `dotnet pack` also produced a local test package with both expected frontend dependencies. No release version changed.
- All four `MetadataNavigationTests` also passed on Firefox with PostgreSQL and Chromium with SQL Server. The additional WebKit run could not launch on Fedora because `libicu74` and `libjpeg-turbo8` were missing. Use the [Ubuntu browser job](../tests/README.md) for WebKit verification.
- No consumer site, external merchant account, live payment service or scheduled feed was changed.

## 5. Give editors optional controls and diagnostics

**Implemented in Lantern House articles.** Editors can ignore the collapsed **Search and sharing** section. The page uses its title, summary or rich body and existing hero image until an editor chooses an override. Clearing the custom text restores generation. The Artists form demonstrates the unchanged default.

- [x] Opt into search fields using `EnableSeo`. Add advanced URL, indexing and image controls individually.
- [x] Use shared title and description rules for the illustrative result and the public head. Count the complete title, including branding and separator when present. Flag missing, duplicate and long values. Only validation errors block saving.
- [x] Preserve word boundaries and decode entities once. Record creation and meaningful changes separately from publication. Derive listing timestamps from the articles those pages display.
- [x] Measure newly uploaded images after resizing. Preserve existing paths. Support contextual descriptions, decorative images, captions and alternate sharing images.

### Keep the model small

Implement [ISeoPage](../src/Common/HypnoTech.Common/Search/SeoFields.cs) on each opted-in model with one nullable `SeoFields Seo` property. Use the same type for different content models. [Article](../examples/HypnoTech.Demo.Models/Article.cs) contains no presentation methods. [DemoSeo](../examples/HypnoTech.Demo.Models/DemoSeo.cs) defines the site title rules, approved sharing images and the selectors for article title and description. Hosts choose their own defaults.

The [article mapping](../examples/HypnoTech.Demo.Admin/DemoCmsMappings.cs) supplies the values that matter for a public change. Use a value with structural equality, such as an anonymous object of scalar fields. A change to an internal flag can then leave the public date alone.

```csharp
map.EnableSeo(DemoSeo.Titles, DemoSeo.Articles,
        a => new { a.Title, a.Summary, a.Body, a.HeroImagePath, a.PublishedAt })
    .WithListing(a => new { a.Title, a.Summary, a.HeroImagePath, a.PublishedAt })
    .WithImages(a => a.HeroImagePath,
        DemoSeo.PreviewImages.ToDictionary(image => image.Path, image => image.Alt))
    .WithSlug()
    .WithIndexing()
    .WithCanonical((_, path, others) => others.Any(article =>
        article.CanIndex() && path == "/articles/" + article.Slug));
```

- `EnableSeo` alone gives editors optional title and description fields. `WithListing` tracks changes to values visible on other pages. Sites without listing pages can omit it.
- `WithImages` connects a mapped image upload and approved alternatives. The existing image remains the default. The decorative checkbox stores empty alt text. Captions belong to the page image and a sharing description can differ. [PageImages](../src/Media/HypnoTech.Media.Frontend/PageImages.cs) returns both uses without altering gallery records. Unsupported image formats and legacy files keep unknown dimensions. Custom upload services can supply dimensions through `AddMeasuredImageAsync`.
- `WithSlug` requires the Phase 2 `AddCmsRoutes` registration. Leave the new slug blank to preserve the existing path. The editor checks the proposal against the current paths and aliases. The route writer checks again when publishing and keeps the old URL as a redirect. The requested slug is transient.
- `WithIndexing` lets editors request `noindex`. `WithCanonical` accepts a local path and a host predicate that checks the destination. The demo requires another existing indexable article. Recheck links if a destination is removed, renamed or excluded. A canonical override does not redirect visitors.
- The [preview](../src/Cms/HypnoTech.Cms/Views/Shared/Cms/Partials/SeoEditor.cshtml) uses the existing authenticated POST, role, action capability and antiforgery checks. **Update preview** submits unsaved text without uploading files or writing a record. Suggestions do not prevent saving. Duplicate checks compare resolved text within the mapped collection. This implementation reads that collection for opted-in forms, so assess the cost for large catalogues before adoption.

### Reuse public rendering and dates

1. Call `UseTitleRules` in `AddPageMetadata` with the same policy as the CMS. The [article view](../examples/HypnoTech.Demo.Website/Views/Articles/Details.cshtml) calls `Model.Images` and `ViewData.SetSeo`. The [shared helper](../src/Frontend/HypnoTech.Frontend/Metadata/SearchPageExtensions.cs) supplies the Phase 1 renderer for both full and partial responses. Search engines can choose different text.
2. Creation and modification times come from the server. Legacy records keep an unknown creation time. Editing the title or SEO fields leaves the original publication date alone. Article social tags report publication and modification separately. Supply related UTC change times to `SetSeo` and `LatestChange` when records rendered on a detail page also change.
3. The [demo sitemap](../examples/HypnoTech.Demo.Website/Services/DemoDiscovery.cs) uses `CanIndex` to omit noindex and alternate canonical articles. It includes the hero and selected preview image and uses the same modification time as the page. The homepage takes the latest listing change from its two stories. Each archive page uses its own ten stories. A search-description edit alone does not advance a listing date. Deleting an item leaves no timestamp on the deleted row. Hosts needing a precise deletion date should also track changes to collection membership.

### Phase 5 compatibility and rollback

- Existing CMS routes, permissions, original controls, search fields and sorting stay in place. The opt-in editor uses a separate form section. No registration is needed for unchanged forms. No automated backfill runs.
- MongoDB keeps the existing `demoArticles` keys and adds an optional `seo` subdocument. See [the demo BSON mappings](../examples/HypnoTech.Demo.Models/DemoMongoModelMappings.cs) for omitting null data and excluding the requested slug. Back up records and upgrade readers before writing new keys.
- Both demo EF contexts store `Seo` as nullable JSON text. Apply the additive PostgreSQL or SQL Server migration from the demo admin before deploying either app. Other hosts choose their own storage and migrations.
- To roll back, stop writes, preserve metadata and keep route history. Restore compatible MongoDB documents before starting readers that reject new fields. Retain the SQL column until the previous apps are verified. The down migrations drop it, so export the values first.

### Phase 5 verification

- `npm run build:frontend` rebuilt the CMS scripts. `npm run check:frontend` and `git diff --check` passed. `./tests/run-solution-tests.sh` built Release with zero warnings or errors and passed all 268 tests with zero skips, including Chromium.

- [Demo integration checks](../tests/HypnoTech.Demo.IntegrationTests/SeoChecks.cs) and [metadata tests](../tests/HypnoTech.Demo.IntegrationTests/PageMetadataTests.cs) passed on the default MongoDB 8 fixture and with `DEMO_MONGO_VERSION=9`. They check unchanged dates and protected dimensions, duplicate and length warnings, rejected destinations, image selection, social dates, canonical overrides and sitemap eligibility.
- The [admin browser journey](../tests/HypnoTech.Demo.EndToEndTests/AdminContentTests.cs) covers a generated title, a preview without saving, a published override, a direct reload, clearing the override, an occupied slug, a redirect and a measured upload. Additional runs passed in Firefox with PostgreSQL and Chromium with SQL Server. WebKit remains for Ubuntu CI.
- `dotnet-ef migrations has-pending-model-changes` found no outstanding changes in either demo admin context. Both generated rollback scripts were inspected without running them against a database.
- `dotnet pack` produced temporary local packages. A separate application restored them locally and exercised the shared helpers with two different content models. No package was published and no private consumer was changed.

## 6. Publish analytics events at the source

The [event bus](../src/Frontend/HypnoTech.Frontend.Frontend/js/events.js) supports optional, argument-free notifications through `events.on`. The [integration guide](frontend-integration.md#optional-browser-events) covers registration, timing, retries and how to adopt the return-page helper. The engine loads no third-party analytics code.

| Event | When it fires |
| --- | --- |
| `page:viewed` | Initial page or winning partial after the metadata, content and page script are current |
| `product:viewed` | Immediately after a page view containing the host's `data-hypnotech-product` detail marker |
| `cart:itemAdded`, `cart:itemRemoved` | One confirmed quantity change per shopper action, including direct additions. Repricing, promotion refreshes and receipt cleanup stay silent |
| `checkout:started` | First valid non-empty basket per checkout view model |
| `checkout:paymentStarted` | Each successful Stripe mount or PayPal handoff |
| `checkout:paymentFailed` | Rejected submission, HTTP payment error or failed Stripe setup. Declines inside a hosted iframe may be invisible |
| `checkout:cancelled` | Verified return with a cancelled order. Exiting a page or editing delivery is insufficient |
| `checkout:completed` | First eligible paid return. Pending and public status pages stay silent |

- [x] Define the counting scope. A reload creates a new view and can start a new checkout. Restoring a live tab adds neither. Stripe uses the existing protected pending-to-receipt transition. PayPal requires a completed sale and a new order completion. A customer who never returns can be missed. Concurrent Stripe returns with the same pending cookie can count twice.
- [x] Send names only. Keep URLs, form values, personal data, discount codes and identifiers out of notifications. Isolate synchronous exceptions and promise rejections from later subscribers and the checkout flow.
- [x] Demonstrate a [local, opt-in recorder](../examples/README.md#inspect-browser-events-locally). Existing commands and their payloads remain available. At site migration, map the events to the existing funnel names and remove equivalent observers in the same rollout.

### Phase 6 verification and rollback

[Browser tests](../tests/HypnoTech.Demo.EndToEndTests/AnalyticsEventTests.cs) exercise direct and partial product views, direct basket commands, blocked writes, quantity edits, exits, restored pages and failing observers. The navigation, catalogue and checkout journeys also cover stale responses, unavailable lines, rejected attempts and retries. [Local payment integration tests](../tests/HypnoTech.Demo.IntegrationTests/StripeCheckoutTests.cs) cover delayed webhooks, verified and unverified returns, cancellations, refreshes and shipment. Use stored orders for reconciliation. Infer abandonment from missing later funnel steps.

Local verification on Fedora passed `npm run build:frontend`, `npm run check:frontend` and `./tests/run-solution-tests.sh` with 272 tests including 30 Chromium journeys. The Firefox rerun passed all 30 journeys, and the focused payment tests passed on MongoDB 8 and 9. WebKit still needs a supported Linux runner. No live provider or external package consumer was exercised in this phase.

To roll back, remove the host adapter, product marker and `<hypnotech-checkout-event />` calls. Keep the original basket cleanup, receipt rendering and webhook handling in place. There is no analytics storage migration. No Walls of Eryx or provider configuration changes are part of this phase.

## Delivery, compatibility and rollback

1. **Characterise first.** Follow [repository guidance](../AGENTS.md) before changing controllers, mappings, repositories or browser behaviour. Capture existing full and partial responses, routes, slug generation, option ordering and checkout outcomes. Start with [frontend integration tests](../tests/HypnoTech.Demo.IntegrationTests/FrontendAsyncTests.cs) and the demo browser suite.
2. **Keep adoption incremental.** Preserve public namespaces, assembly names, DI behaviour, existing routes, response fields, asset paths and stored names. Use additive contracts and opt-in registration. Keep I/O asynchronous and propagate cancellation. Test older consumers with the default configuration and an opted-in demo using packaged assets.
3. **Rehearse storage changes.** Extend [shared persistence contracts](persistence-contracts.md) across both MongoDB versions in the [compatibility matrix](compatibility.md), PostgreSQL and SQL Server. Check old documents with missing fields, edit round trips, nested IDs, alias uniqueness and concurrent writes. Test older readers against new fields before promising downgrade compatibility. Back up, dry-run and verify any backfill. Document restore or down-migration steps before enabling writes.
4. **Verify each change.** Run applicable [engine tests](../tests/README.md), architecture checks, Release builds and browser tests. Use local protocol stubs for payment and external integrations. Rebuild authored frontend assets with `npm run build:frontend`, review generated bundles and run `npm run check:frontend`. Record executed checks, skipped coverage and remaining risks.
5. **Roll out by capability.** Pilot metadata on one demo route. Compare direct HTML, partial JSON and the resulting DOM. Review redirects and feed diffs before enabling endpoints. Verify an external package consumer separately. On regression, disable the affected capability, restore the previous renderer or feed and retain published URL aliases and merchant IDs. Never let rollback interrupt payment reconciliation.

### Design decisions

| Decision | Recommended starting point |
| --- | --- |
| How should sites adopt metadata? | Opt in through the shared helper, retain the old partial response and support legacy `ViewData` |
| Where should URL history live? | A provider-backed alias store keyed by route scope and permanent content ID, readable without the CMS |
| Where should editor overrides live? | Prefer optional host-mapped fields. Evaluate separate storage for hosts with immutable content models |
| How much inventory support is needed? | Explicit sellability and per-option restrictions first. Defer quantity reservation |
| Where do Google-specific rules live? | Keep public quotes in Ecommerce and opt into markup and XML independently through `HypnoTech.Ecommerce.GoogleListings` |
| What does purchase deduplication guarantee? | Suppress sequential receipt refreshes across instances sharing the same keys and order store. Concurrent Stripe returns can duplicate a browser event |
