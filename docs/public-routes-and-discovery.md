# Public URLs and discovery in HypnoTech v1.3

## Choose a slug policy

Use the smallest policy that fits a route family. A title correction rarely warrants changing a published URL.

| Requirement | CMS setup | Cost |
| --- | --- | --- |
| Keep current behaviour | Leave `MapGeneratedMember` alone | Recomputes the value on every save |
| Keep the first slug, with uniqueness already handled by the host | Append `.GenerateOnce()` | One read of the saved record on edit, no route store |
| Handle duplicate names, imports or intentional URL changes | Register `AddCmsRoutes` for that model | A versioned route history per host, prefix and language |

For a fixed slug, use this mapping.

```csharp
map.MapGeneratedMember(article => article.Slug, article => article.Title.GenerateSlug())
    .GenerateOnce();
```

Adds and duplicates use the generator. Edits restore the stored field by ID even if someone changes a hidden input. Existing records keep their exact value, including an empty legacy value. Check for blanks and duplicates before adoption. This option supplies neither uniqueness nor redirects. Use it on a mapped top-level field with an ID and a separate uniqueness guarantee. Pick one policy per field.

## Managed routes

The [Lantern House Admin](../examples/HypnoTech.Demo.Admin/Startup.cs) exercises managed routes for articles, events and products. A made-up venue story illustrates the flow.

1. Publish **Night Sessions**. Its generated URL is `/articles/night-sessions`. A second article with the same title gets `/articles/night-sessions-2`.
2. Edit the first title to **Night Sessions 2027**. The public path stays `/articles/night-sessions`. An edit still coordinates with competing writers and advances the cache version. It skips saving unchanged path data.
3. Approve a new path `/articles/night-shows`. Both paths now belong to the same permanent record ID. The old path is reserved.
4. Later move the record to `/articles/season/night-shows` on a host with that route. Requests for either earlier path go directly to the latest published path in one 301. No redirect chain needs maintenance.

Ordinary successful requests are served by MVC without reading route history. For an unhandled GET or HEAD, the [discovery middleware](../src/Frontend/HypnoTech.Frontend/Discovery/DiscoveryMiddleware.cs) looks up the requested path and calls the host's publication check. The check must verify the current URL resolves to the **same ID** and the content is public. Missing targets, unpublished entries and self-redirects get no redirect. Other verbs bypass discovery. A redirect discards the old query string.

### Registration

Keep the existing generated field in the CMS mapping. Register the policy in Admin with `HypnoTech.Cms.Services` and `HypnoTech.Common.Dal.Routing`.

```csharp
services.AddCmsRoutes(new CmsSlugPolicy<Article>(
    new RouteScope("example.test", "/articles", "en"),
    article => article.Slug,
    (article, slug) => article.Slug = slug));
```

The optional delegates `ReviewedSlug`, `Regenerate` and `IsPublished` let the host supply a trusted override, explicitly rerun generation or mark a draft. The default preserves a stored path on edit. Never wire a raw hidden value to the approval delegate. Registration is per mapped type. For a multilingual site, use distinct public prefixes or select the matching language in the host's routing and publication logic.

Use matching `PublishedFamily` entries in the website. See [DemoDiscovery](../examples/HypnoTech.Demo.Website/Services/DemoDiscovery.cs). `ConfigureHypnoTech` inserts the middleware when `AddPublicDiscovery` is registered. Custom pipelines can use `UsePublicDiscovery()` after static files and status-code handling, before MVC. Register [page metadata](frontend-integration.md#opt-in-to-shared-page-metadata) for `PublicUrls`.

### Review, import and recover

- Supply the complete catalogue to `new PublicRoutes(repository).PreviewAsync(scope, changes, token)`. Compare the proposed paths and aliases against the source and inspect all issues. This never acquires the write reservation. Use `SlugMode.Manual` to test exact imported paths and `Generate` for new generated candidates. Paths must start with the configured prefix. Use letters, digits, underscores or hyphens in each segment. Path comparisons ignore case. Customise `RouteScope.Reserved` for the host's action names.
- The CMS imports existing paths on the first managed write in an empty scope. For a bulk cutover, import every existing path by permanent ID before changing any of them. A partial import cannot protect omitted records. Apply changes in stable order inside `UpdateAsync`. For a parent rename call `batch.Set` for each affected child, with its complete new path and unchanged ID. Persist the matching content in the same callback. The host owns content transactions and parent relationships.
- Use `batch.Retire(id)` on deletion or unpublication. Preserve all claims, including the current path. Republish the same ID with `Published = true` to restore the old redirects. An unrelated record may never claim an old path. Host controllers remain responsible for withholding unpublished pages on direct requests.
- A future optional CMS screen can show current and previous paths, the permanent ID, missing targets and a preview before a role-authorised, antiforgery-protected change. It should use the same validation and publication callbacks. There is no redirect editing UI in this phase.

### Storage and rollback

MongoDB creates `publicRoutes` on first use. EF hosts call `modelBuilder.AddHypnoTechPublicRoutes()` in both models and apply the Admin migration before enabling the feature. The demo includes PostgreSQL and SQL Server migrations. The existing CMS model, BSON, IDs, form routes, permissions and ordering stay intact.

The store keeps one versioned row or document per scope. It serializes writes within a scope, including concurrent inserts by separate processes. A failed callback leaves the previous history in place. The store and the content repository **do not share a transaction**. If a process stops between saving content and committing history, a pending reservation can remain. Stop writers, back up both stores, compare the saved paths and IDs with the last history and reconcile any committed content. Clear pending only through a version-checked replacement after confirming the writer has stopped. Do not discard historical aliases. Bulk callbacks should be transactional or recoverable.

This design suits modest catalogues. History must fit in one provider record, including MongoDB's document limit. Writes read the scope, and alias lookups load its history. For a high-volume family, use smaller independent scopes or a different storage design before rollout.

To roll back, stop managed writes, retain a backup of `publicRoutes` and serve any published aliases at the proxy. Restore the previous registrations and keep stored slugs unchanged. Removing the table destroys history. Older generated mappings can change slugs on the next edit.

## Sitemap and robots

The host controls publication. The Lantern House website leaves both files disabled by default. Enable them only in the intended environment. This example uses the demo's configured public origin for local testing.

```json
{
  "Discovery": {
    "PublishSitemap": true,
    "RobotsRules": "User-agent: *\\nDisallow: /Checkout",
    "MaxUrls": 3
  }
}
```

The small limit demonstrates a split index. Use the defaults for ordinary deployments. The configured `CanonicalUrl` scheme and authority must match the request. Keep publication disabled on previews even behind a proxy. Configure trusted forwarded headers in the host. Define `ExcludePath` for proxy-owned paths and excluded content. Existing static files win. Leave `RobotsRules` null to delegate robots entirely. A host can choose crawler-specific rules. Robots directives control crawling, while page-level `noindex` controls indexing and authentication protects private data.

Implement `ISitemapProvider.GetPagesAsync` in the host and register it as an `ISitemapProvider`. Stream successful, public canonical paths in stable order. The host knows which routes exist. Discovery makes no loopback requests. Supply decoded root-relative paths, validated `PageNumber`, optional public images and a real public modification time. Unknown times are omitted. Never pass draft records, signed URLs, transaction data or arbitrary query parameters.

- `ProductSitemapProvider` uses the host's canonical product route once per product. Omit unavailable pages by returning null from its mapping.
- `MediaSitemapProvider` accepts mappings for non-empty galleries and eligible videos. Return null for items without an indexable detail page. Lantern House has a combined Media page, so it registers that page alone.
- The XML writer deduplicates by canonical URL in provider order, keeps the first entry, escapes text and splits by count and uncompressed UTF-8 bytes. The default limits are 50,000 URLs and 52,428,800 bytes. Each entry and the index must fit the byte limit. Reserve `/sitemap.xml` and `/sitemap-N.xml` together.
- The in-process cache holds the generated files for the configured public origin. Changes to a registered route family's version invalidate it across Admin and Website processes, including image edits. Other publishers must signal `SitemapCache.Invalidate()` in each website process after changes. The default expiry is five minutes. Providers can stream, but the existing media and product repositories load their source lists and the cache retains all generated parts.
