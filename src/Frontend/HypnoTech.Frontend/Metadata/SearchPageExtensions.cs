using System;
using HypnoTech.Common.Search;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace HypnoTech.Frontend.Metadata;

public static class SearchPageExtensions
{
    public static void SetSeo<T>(this ViewDataDictionary data, T page, SearchContent<T> source,
        string path, SocialImage image = null, string type = null, DateTimeOffset? published = null,
        params DateTime?[] relatedChanges) where T : ISeoPage
    {
        var title = source.Title(page);
        var description = source.Description(page);
        data["Title"] = title;
        data["Description"] = description;
        data["CanonicalUrl"] = path;
        data["Image"] = image?.Url;
        var fields = page.Seo ?? new();
        data[PageMetadata.GeneratedKey] = new PageMetadata
        {
            Title = title,
            Description = description,
            CanonicalUrl = path,
            Image = image,
            OpenGraphType = type,
            Published = published,
            Modified = fields.LatestChange(relatedChanges)
        };
        data[nameof(PageMetadata)] = new PageMetadata
        {
            Title = SearchText.Clean(fields.Title),
            Description = SearchText.Clean(fields.Description),
            CanonicalUrl = SearchText.Clean(fields.CanonicalUrl),
            Robots = fields.NoIndex ? "noindex" : null
        };
    }
}
