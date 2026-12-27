using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HypnoTech.Frontend.Metadata;

/// <summary>Build public links independently of the request host or payment callback settings.</summary>
public sealed class PublicUrls
{
    private readonly Uri _origin;
    private readonly HashSet<string> _approved = new(StringComparer.OrdinalIgnoreCase);

    public PublicUrls(IConfiguration configuration, IOptions<PageMetadataOptions> options, ILogger<PublicUrls> logger)
    {
        _origin = ReadOrigin(configuration["CanonicalUrl"]);
        _approved.Add(_origin.GetLeftPart(UriPartial.Authority));
        foreach (var origin in options.Value.AdditionalCanonicalOrigins)
        {
            _approved.Add(ReadOrigin(origin).GetLeftPart(UriPartial.Authority));
        }

        if (Uri.TryCreate(configuration["HostURL"], UriKind.Absolute, out var host) &&
            !SameOrigin(host, _origin))
        {
            logger.LogWarning("HostURL and CanonicalUrl have different origins. Check public links and callbacks.");
        }
    }

    private static bool SameOrigin(Uri a, Uri b) => a.Scheme == b.Scheme && a.Authority == b.Authority;

    private static Uri ReadOrigin(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") ||
            url.AbsolutePath != "/" || url.UserInfo.Length != 0 || url.Query.Length != 0 || url.Fragment.Length != 0)
        {
            throw new InvalidOperationException("Page metadata requires an absolute HTTP(S) origin without credentials, path, query or fragment.");
        }
        return url;
    }

    public string Absolute(string pathOrUrl) => Resolve(pathOrUrl)?.GetLeftPart(UriPartial.Query);

    private Uri Resolve(string pathOrUrl)
    {
        pathOrUrl = pathOrUrl?.Trim();
        if (string.IsNullOrWhiteSpace(pathOrUrl) || pathOrUrl.StartsWith("//", StringComparison.Ordinal) ||
            pathOrUrl.Contains('\\') || !Uri.TryCreate(_origin, pathOrUrl, out var url) ||
            url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0)
        {
            return null;
        }
        return url;
    }

    public string Canonical(HttpRequest request, string pathOrUrl = null,
        IReadOnlyList<string> queryKeys = null, int? pageNumber = null)
    {
        if (pathOrUrl != null && string.IsNullOrWhiteSpace(pathOrUrl))
        {
            return null;
        }

        var path = request.PathBase.Add(request.Path).ToUriComponent();
        var uri = Resolve(pathOrUrl ?? (path.Length == 0 ? "/" : path));
        if (uri == null || !_approved.Contains(uri.GetLeftPart(UriPartial.Authority)))
        {
            return null;
        }

        var result = uri.GetLeftPart(UriPartial.Path);
        var supplied = QueryHelpers.ParseQuery(uri.Query);
        foreach (var key in queryKeys ?? [])
        {
            if (string.IsNullOrWhiteSpace(key) || key.Equals("page", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var values = supplied.TryGetValue(key, out var explicitValues) ? explicitValues : request.Query[key];
            foreach (var value in values)
            {
                result = QueryHelpers.AddQueryString(result, key, value);
            }
        }
        return pageNumber > 1
            ? QueryHelpers.AddQueryString(result, "page", pageNumber.Value.ToString(CultureInfo.InvariantCulture))
            : result;
    }
}
