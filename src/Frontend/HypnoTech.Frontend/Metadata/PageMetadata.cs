using System;
using System.Collections.Generic;
using System.Text.Json;
using HypnoTech.Common.Search;

namespace HypnoTech.Frontend.Metadata;

/// <summary>Assign to ViewData[nameof(PageMetadata)]. Null inherits, empty text suppresses.</summary>
public sealed class PageMetadata
{
    public const string GeneratedKey = "GeneratedPageMetadata";

    public string Title { get; init; }
    public bool? IncludeSiteName { get; init; }
    public string Description { get; init; }
    public string CanonicalUrl { get; init; }
    public string Robots { get; init; }
    public string OpenGraphType { get; init; }
    public DateTimeOffset? Published { get; init; }
    public DateTimeOffset? Modified { get; init; }
    public string Card { get; init; }
    public SocialImage Image { get; init; }
    public IReadOnlyDictionary<string, string> Alternates { get; init; }
    public IReadOnlyList<object> JsonLd { get; init; }

    // Only the host knows which parameters represent distinct public content.
    public IReadOnlyList<string> QueryKeys { get; init; }
    public int? PageNumber { get; init; }
}

public sealed record SocialImage(string Url, string Alt = null, int? Width = null, int? Height = null);

public sealed class PageMetadataOptions
{
    public void UseTitleRules(TitleRules rules)
    {
        SiteName = rules.SiteName;
        TitleSeparator = rules.Separator;
        TitleTarget = rules.Target;
        TitleWarningThreshold = rules.Warning;
    }

    public string SiteName { get; set; }
    public string TitleSeparator { get; set; } = " - ";
    public int TitleTarget { get; set; } = 50;
    public int TitleWarningThreshold { get; set; } = 55;
    public PageMetadata Defaults { get; set; } = new();
    public IReadOnlyList<string> AdditionalCanonicalOrigins { get; set; } = [];
}

/// <summary>The shared wire and Razor representation. Social keys include their prefixes.</summary>
public sealed record ResolvedPageMetadata(
    string Title,
    string Description,
    string CanonicalUrl,
    string Robots,
    IReadOnlyDictionary<string, string> Alternates,
    IReadOnlyDictionary<string, string> OpenGraph,
    IReadOnlyDictionary<string, string> Twitter,
    IReadOnlyList<JsonElement> JsonLd);
