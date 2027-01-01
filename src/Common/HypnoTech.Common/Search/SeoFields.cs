using System;
using System.Text.Json.Serialization;

namespace HypnoTech.Common.Search;

// Host-owned, optional metadata. A missing value inherits the page's generated content.
public sealed record SeoFields
{
    // Form intent only. The Phase 2 route writer owns the permanent slug.
    [JsonIgnore]
    public string RequestedSlug { get; set; }

    public string Title { get; set; }
    public string Description { get; set; }
    public string CanonicalUrl { get; set; }
    public bool NoIndex { get; set; }
    public string ImageAlt { get; set; }
    public bool Decorative { get; set; }
    public string Caption { get; set; }
    public string SocialImagePath { get; set; }
    public string SocialAlt { get; set; }

    // The CMS replaces these values from the stored record and the upload result.
    public int? Width { get; set; }
    public int? Height { get; set; }
    public DateTime? CreatedUtc { get; set; }
    public DateTime? ModifiedUtc { get; set; }
    public DateTime? ListingModifiedUtc { get; set; }

    public DateTime? LatestChange(params DateTime?[] related)
    {
        var latest = ModifiedUtc ?? CreatedUtc;
        foreach (var time in related)
        {
            if (time.HasValue && (!latest.HasValue || time > latest))
            {
                latest = time;
            }
        }

        return latest;
    }
}

public interface ISeoPage
{
    SeoFields Seo { get; set; }
}

public sealed record SearchContent<T>(Func<T, string> Title, Func<T, string> Description);

public static class SearchPages
{
    public static bool CanIndex(this ISeoPage page) => page.Seo?.NoIndex != true && page.Seo?.CanonicalUrl == null;
}
