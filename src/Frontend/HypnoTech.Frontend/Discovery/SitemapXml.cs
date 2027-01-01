using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using HypnoTech.Common.Dal.Routing;
using HypnoTech.Common.Discovery;
using HypnoTech.Frontend.Metadata;

namespace HypnoTech.Frontend.Discovery;

internal static class SitemapXml
{
    private static readonly XNamespace Sitemap = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private static readonly XNamespace Image = "http://www.google.com/schemas/sitemap-image/1.1";
    private static readonly string[] PrivateRoots =
        ["api", "cms", "admin", "account", "cart", "checkout", "error", "private", "payment", "receipt", "orders"];

    private static bool PublicPath(string path, DiscoveryOptions options)
    {
        if (string.IsNullOrEmpty(path) || path[0] != '/' || path.Contains("//", StringComparison.Ordinal) ||
            path.IndexOfAny(['?', '#', '\\', '%', ';']) >= 0 || path.Any(char.IsControl) ||
            options.ExcludePath(path))
        {
            return false;
        }
        var segments = path.Split('/');
        return !segments.Any(segment => segment is "." or "..") &&
            !PrivateRoots.Contains(segments[1], StringComparer.OrdinalIgnoreCase);
    }

    internal static async Task<IReadOnlyDictionary<string, byte[]>> BuildAsync(DiscoveryOptions options, PublicUrls urls,
        IEnumerable<ISitemapProvider> providers, IReadOnlyList<RouteBatch> routes, CancellationToken token)
    {
        var documents = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var batch = new List<XElement>();
        var root = new XElement(Sitemap + "urlset", new XAttribute(XNamespace.Xmlns + "image", Image));
        // Measure complete UTF-8 bodies. A standalone element includes namespace declarations,
        // so summing their lengths is a conservative bound on the final shared-namespace XML.
        var overhead = Encoding.UTF8.GetByteCount(root.ToString(SaveOptions.DisableFormatting)) + 16;
        var bytes = overhead;

        void Flush()
        {
            var name = $"/sitemap-{documents.Count + 1}.xml";
            if (options.ExcludePath(name))
            {
                throw new InvalidOperationException("A generated sitemap part conflicts with a reserved path.");
            }
            documents.Add(name, Encode(new XElement(root.Name, root.Attributes(), batch), options.MaxBytes));
            batch.Clear();
            bytes = overhead;
        }

        foreach (var provider in providers)
        {
            await foreach (var page in provider.GetPagesAsync(token).WithCancellation(token))
            {
                token.ThrowIfCancellationRequested();
                if (!page.Indexable || page.StatusCode != 200 || page.PageNumber < 1 || !PublicPath(page.Path, options))
                {
                    continue;
                }
                if (routes.Any(batch => batch.FindByPath(page.Path) is { } row &&
                    (!row.Published || row.Path != page.Path)))
                {
                    continue;
                }
                var location = urls.Absolute(page.Path);
                if (location == null)
                {
                    continue;
                }
                if (page.PageNumber > 1)
                {
                    location += "?page=" + page.PageNumber.Value.ToString(CultureInfo.InvariantCulture);
                }
                if (!seen.Add(location))
                {
                    continue;
                }

                var entry = new XElement(Sitemap + "url", new XElement(Sitemap + "loc", location));
                if (page.Modified is { } date && date != default)
                {
                    entry.Add(new XElement(Sitemap + "lastmod", date.UtcDateTime.ToString("O", CultureInfo.InvariantCulture)));
                }
                foreach (var image in (page.Images ?? []).Select(urls.Absolute).Where(item => item != null)
                    .Where(item => PublicPath(new Uri(item).LocalPath, options))
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(1000))
                {
                    entry.Add(new XElement(Image + "image", new XElement(Image + "loc", image)));
                }
                var size = Encoding.UTF8.GetByteCount(entry.ToString(SaveOptions.DisableFormatting));
                if (batch.Count > 0 && (batch.Count == options.MaxUrls || bytes + size > options.MaxBytes))
                {
                    Flush();
                }
                batch.Add(entry);
                bytes += size;
            }
        }
        if (documents.Count == 0)
        {
            return new Dictionary<string, byte[]> { ["/sitemap.xml"] = Encode(new XElement(root.Name, root.Attributes(), batch), options.MaxBytes) };
        }
        Flush();
        if (documents.Count > 50_000)
        {
            throw new InvalidOperationException("Too many sitemap parts for one index.");
        }
        var index = new XElement(Sitemap + "sitemapindex", documents.Keys.Select(path =>
            new XElement(Sitemap + "sitemap", new XElement(Sitemap + "loc", urls.Absolute(path)))));
        documents.Add("/sitemap.xml", Encode(index, options.MaxBytes));
        return documents;
    }

    private static byte[] Encode(XElement document, int limit)
    {
        var data = Encoding.UTF8.GetBytes(document.ToString(SaveOptions.DisableFormatting));
        if (data.Length > limit)
        {
            throw new InvalidDataException("A sitemap entry or index exceeds the configured byte limit.");
        }
        return data;
    }
}
