using System.Collections.Generic;
using HypnoTech.Common.Search;

namespace HypnoTech.Cms.Forms;

public sealed record SeoPreview(string Title, int Length, string Description, List<string> Warnings);

public sealed record SeoEditor(SeoFields Fields, SeoPreview Preview, bool AllowSlug,
    string CurrentSlug, string RequestedSlug, bool AllowCanonical, bool AllowIndexing,
    IReadOnlyDictionary<string, string> Images)
{
    public string Error { get; internal set; }
}
