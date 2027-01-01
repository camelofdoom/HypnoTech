using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using HypnoTech.Cms.Forms;
using HypnoTech.Cms.Models;
using HypnoTech.Common.Search;
using static HypnoTech.Common.Search.SearchText;

namespace HypnoTech.Cms;

public static class SeoRegistration
{
    public static SeoMapping<T> EnableSeo<T>(this FormClassMapping<T> map, TitleRules rules,
        SearchContent<T> source, Func<T, object> publicContent)
        where T : class, ISeoPage
    {
        if (map.Seo != null)
        {
            throw new InvalidOperationException("SEO is already enabled for this form.");
        }

        return map.Seo = new(rules, source.Title, source.Description, publicContent);
    }
}

public sealed class SeoMapping<T>
{
    private readonly TitleRules _rules;
    private readonly Func<T, string> _title;
    private readonly Func<T, string> _description;
    private readonly Func<T, object> _content;
    private Func<T, object> _listing;
    private bool _slug;
    private Func<T, string, IEnumerable<T>, bool> _canonical;
    private bool _indexing;
    private IReadOnlyDictionary<string, string> _images;
    private Func<T, string> _image;
    internal string ImageField { get; private set; }

    internal SeoMapping(TitleRules rules, Func<T, string> title, Func<T, string> description, Func<T, object> content)
    {
        _rules = rules;
        _title = title;
        _description = description;
        _content = content;
    }

    public SeoMapping<T> WithListing(Func<T, object> content)
    {
        _listing = content;
        return this;
    }

    public SeoMapping<T> WithSlug()
    {
        _slug = true;
        return this;
    }

    public SeoMapping<T> WithIndexing()
    {
        _indexing = true;
        return this;
    }

    // Hosts explicitly allow destinations served on the canonical origin.
    public SeoMapping<T> WithCanonical(Func<T, string, IEnumerable<T>, bool> allowed)
    {
        _canonical = allowed;
        return this;
    }

    public SeoMapping<T> WithImages(Expression<Func<T, string>> image, IReadOnlyDictionary<string, string> choices)
    {
        ImageField = PropertyName(image);
        _image = image.Compile();
        _images = choices;
        return this;
    }

    private static string PropertyName(Expression<Func<T, string>> property) =>
        property.Body is MemberExpression member && member.Expression == property.Parameters[0] ?
            member.Member.Name : throw new ArgumentException("Select a direct string property.");

    internal string RequestedSlug(T model) => _slug ? Clean(Fields(model).RequestedSlug) : null;

    private static SeoFields Fields(T item) => (item as ISeoPage)?.Seo ?? new();
    private string Title(T item) => _rules.Format(Clean(Fields(item).Title) ?? _title(item));
    private string Description(T item) => PlainText(Clean(Fields(item).Description) ?? _description(item));

    internal SeoEditor Editor(T model, string currentSlug, IEnumerable<T> others)
    {
        var fields = Fields(model);
        var title = model == null ? "" : Title(model);
        var length = TitleRules.Count(title);
        var description = model == null ? null : Description(model);
        var warnings = new List<string>();
        if (model != null)
        {
            if (Clean(fields.Title) == null && Clean(_title(model)) == null)
            {
                warnings.Add("The page has no title.");
            }
            else if (others.Any(row => string.Equals(title, Title(row), StringComparison.OrdinalIgnoreCase)))
            {
                warnings.Add("Another page uses this title.");
            }

            if (length > _rules.Warning)
            {
                warnings.Add($"Consider a shorter title. Aim for {_rules.Target} characters.");
            }

            if (description == null)
            {
                warnings.Add("The page has no description.");
            }
            else if (others.Any(row => string.Equals(description, Description(row), StringComparison.OrdinalIgnoreCase)))
            {
                warnings.Add("Another page uses this description.");
            }
        }

        var editor = new SeoEditor(fields, new(title, length, description, warnings), _slug,
            currentSlug, RequestedSlug(model), _canonical != null, _indexing, _images);
        editor.Error = DestinationError(model, others);
        return editor;
    }

    internal string DestinationError(T model, IEnumerable<T> others)
    {
        var fields = Fields(model);
        if (_canonical != null && Clean(fields.CanonicalUrl) is { } url &&
            (!LocalPath(url) || !_canonical(model, url, others)))
        {
            return "Choose an approved local page path or clear the preferred URL.";
        }

        if (_images != null && Clean(fields.SocialImagePath) is { } path && !_images.ContainsKey(path))
        {
            return "Choose an available sharing image or use the page image.";
        }

        return null;
    }

    private static bool LocalPath(string url) =>
        url.StartsWith('/') && !url.Contains("//", StringComparison.Ordinal) &&
        url.All(c => char.IsLetterOrDigit(c) || c is '/' or '-' or '_');

    internal void Prepare(T model, T stored, UploadedImage uploaded)
    {
        var page = (ISeoPage)model;
        var old = Fields(stored);
        var fields = page.Seo ?? (stored == null ? new SeoFields() : old);
        var sameImage = stored != null && _image?.Invoke(stored) == _image?.Invoke(model);
        var next = old with
        {
            Title = Clean(fields.Title),
            Description = Clean(fields.Description),
            CanonicalUrl = _canonical == null ? old.CanonicalUrl : Clean(fields.CanonicalUrl),
            NoIndex = _indexing ? fields.NoIndex : old.NoIndex
        };
        if (_image != null)
        {
            next = next with
            {
                SocialImagePath = Clean(fields.SocialImagePath),
                SocialAlt = Clean(fields.SocialAlt),
                Decorative = fields.Decorative,
                ImageAlt = fields.Decorative ? "" : Clean(fields.ImageAlt),
                Caption = Clean(fields.Caption),
                Width = uploaded != null ? uploaded.Width : sameImage ? old.Width : null,
                Height = uploaded != null ? uploaded.Height : sameImage ? old.Height : null
            };
        }
        var now = DateTime.UtcNow;
        if (stored == null)
        {
            next.CreatedUtc = now;
        }

        if (_listing != null && (stored == null || !Equals(_listing(model), _listing(stored))))
        {
            next.ListingModifiedUtc = now;
        }

        if (stored == null || next != old || uploaded != null || !Equals(_content(model), _content(stored)))
        {
            next.ModifiedUtc = now;
        }

        page.Seo = next == new SeoFields() ? null : next;
    }
}
