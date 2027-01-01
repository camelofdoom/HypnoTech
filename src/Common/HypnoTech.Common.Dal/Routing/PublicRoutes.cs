using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;

namespace HypnoTech.Common.Dal.Routing;

public sealed class PublicRoutes(IPublicRouteRepository repository)
{
    public static RouteBatch Open(RouteScope scope, RouteSnapshot snapshot)
    {
        if (scope.Key != snapshot.Scope)
        {
            throw new ArgumentException("The stored route family does not match the requested scope.");
        }
        return new(scope, JsonSerializer.Deserialize<PublicRoute[]>(snapshot.Data));
    }

    public async Task<RouteBatch> ReadAsync(RouteScope scope, CancellationToken cancellationToken = default) =>
        Open(scope, await repository.ReadAsync(scope.Key, cancellationToken));

    // Supply the complete desired catalogue. Missing targets are reported, never deleted.
    public async Task<RouteReport> PreviewAsync(RouteScope scope, IEnumerable<RouteChange> catalogue,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await repository.ReadAsync(scope.Key, cancellationToken);
        var batch = Open(scope, snapshot);
        var issues = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (snapshot.Pending)
        {
            issues.Add("A write is pending. Check the content before recovery.");
        }
        foreach (var change in catalogue)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(change.Id) || !ids.Add(change.Id))
            {
                issues.Add($"Missing or duplicate ID: {change.Id}");
                continue;
            }
            try
            {
                batch.Set(change);
            }
            catch (RouteConflictException error)
            {
                issues.Add($"{change.Id}: {error.Message}");
            }
        }
        issues.AddRange(batch.Entries.Where(row => !ids.Contains(row.Id)).Select(row => $"Missing target: {row.Id}"));
        return new(batch.Entries.ToArray(), issues);
    }

    // Serialize writers across processes, without assuming replica-set transactions.
    // Never retry a content write. Readers see the last committed history until finalisation.
    public async Task UpdateAsync(RouteScope scope, Func<RouteBatch, CancellationToken, Task> write,
        CancellationToken cancellationToken = default)
    {
        var key = scope.Key;
        RouteSnapshot current;
        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            current = await repository.ReadAsync(key, cancellationToken);
            if (!current.Pending && await repository.TryReplaceAsync(current with { Pending = true, Data = null }, cancellationToken))
            {
                break;
            }
            if (attempt >= 100)
            {
                throw new RouteConflictException("The route family is busy. Check for an interrupted publication.");
            }
            await Task.Delay(Math.Min(100, 10 + attempt * 5), cancellationToken);
        }

        var release = current with { Version = current.Version + 1, Data = null };
        string data;
        try
        {
            var batch = Open(scope, current);
            await write(batch, cancellationToken);
            data = batch.Changed ? JsonSerializer.Serialize(batch.Entries) : null;
        }
        catch
        {
            // Even a cancelled HTTP request must release its reservation.
            await FinishAsync(release);
            throw;
        }
        await FinishAsync(release with { Data = data });
    }

    private async Task FinishAsync(RouteSnapshot snapshot)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        if (!await repository.TryReplaceAsync(snapshot, timeout.Token))
        {
            throw new RouteConflictException("Route history changed during publication. Reconcile it with the catalogue.");
        }
    }
}
