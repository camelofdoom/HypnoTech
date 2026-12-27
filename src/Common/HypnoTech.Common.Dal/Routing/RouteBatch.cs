using System;
using System.Collections.Generic;
using System.Linq;

namespace HypnoTech.Common.Dal.Routing;

public sealed record RouteScope(string Host, string Prefix, string Language)
{
    public string Key
    {
        get
        {
            var key = $"{Host}|{Prefix}|{Language}".ToLowerInvariant();
            if (key.Length > 400 || Uri.CheckHostName(Host) == UriHostNameType.Unknown ||
                !RouteBatch.ValidPath(Prefix) || !RouteBatch.ValidSegment(Language))
            {
                throw new ArgumentException("Invalid host, route prefix or language.");
            }
            return key;
        }
    }

    public IReadOnlyList<string> Reserved { get; init; } = ["index", "create", "edit", "delete", "api", "checkout", "admin"];
}

public sealed record PublicRoute(string Id, string Path, bool Published, string[] Aliases);
public enum SlugMode { Preserve, Manual, Generate }
public sealed record RouteChange(string Id, string Path, SlugMode Mode = SlugMode.Preserve, bool Published = true);
public sealed record RouteReport(IReadOnlyList<PublicRoute> Proposed, IReadOnlyList<string> Issues);

public sealed class RouteConflictException(string message) : InvalidOperationException(message);

/// <summary>One route family. Paths are local, decoded paths including the route prefix.</summary>
public sealed class RouteBatch
{
    private readonly RouteScope _scope;
    private readonly Dictionary<string, PublicRoute> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _owners = new(StringComparer.OrdinalIgnoreCase);

    internal RouteBatch(RouteScope scope, IEnumerable<PublicRoute> rows)
    {
        _scope = scope;
        foreach (var row in rows)
        {
            _entries.Add(row.Id, row);
            foreach (var path in row.Aliases.Append(row.Path))
            {
                Validate(path);
                _owners.Add(path, row.Id);
            }
        }
    }

    internal bool Changed { get; private set; }

    public IReadOnlyCollection<PublicRoute> Entries => _entries.Values;

    internal static bool ValidSegment(string value) => !string.IsNullOrEmpty(value) &&
        value.Any(char.IsLetterOrDigit) && value.All(c => char.IsLetterOrDigit(c) || c is '-' or '_');

    internal static bool ValidPath(string path) => path is { Length: > 1 and <= 1024 } &&
        path[0] == '/' && path[1..].Split('/').All(ValidSegment);

    private void Validate(string path)
    {
        if (!ValidPath(path) || !path.StartsWith(_scope.Prefix + "/", StringComparison.OrdinalIgnoreCase) ||
            _scope.Reserved.Contains(path.Split('/')[^1], StringComparer.OrdinalIgnoreCase))
        {
            throw new RouteConflictException("The path is empty, invalid, reserved or outside its route family.");
        }
    }

    public PublicRoute FindByPath(string path) =>
        _owners.TryGetValue(path, out var id) ? _entries[id] : null;

    public PublicRoute Set(RouteChange change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(change.Id);
        _entries.TryGetValue(change.Id, out var previous);
        var path = previous != null && change.Mode == SlugMode.Preserve ? previous.Path : change.Path;
        Validate(path);

        // Retired paths stay reserved, including for their original owner. Reusing a cached
        // permanent redirect in the opposite direction could produce a browser loop.
        var suffix = 2;
        while (_owners.ContainsKey(path) && !string.Equals(previous?.Path, path, StringComparison.OrdinalIgnoreCase))
        {
            if (change.Mode != SlugMode.Generate)
            {
                throw new RouteConflictException($"The path '{path}' is already a current path or redirect.");
            }
            path = $"{change.Path}-{suffix++}";
            Validate(path);
        }

        var aliases = previous?.Aliases ?? [];
        if (previous != null)
        {
            if (string.Equals(previous.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                if (previous.Published == change.Published)
                {
                    return previous;
                }
                path = previous.Path;
            }
            else
            {
                aliases = [.. aliases, previous.Path];
            }
        }

        Changed = true;
        _owners[path] = change.Id;
        return _entries[change.Id] = new(change.Id, path, change.Published, aliases);
    }

    public void Retire(string id)
    {
        if (_entries.TryGetValue(id, out var entry))
        {
            Changed = true;
            _entries[id] = entry with { Published = false };
        }
    }

    // CMS repositories allocate permanent IDs during insertion.
    public void AssignInsertedId(string provisional, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var entry = _entries[provisional];
        if (_entries.ContainsKey(id) || entry.Aliases.Length != 0)
        {
            throw new RouteConflictException("Invalid permanent ID for new content.");
        }
        Changed = true;
        _entries.Remove(provisional);
        _entries.Add(id, entry with { Id = id });
        _owners[entry.Path] = id;
    }
}
