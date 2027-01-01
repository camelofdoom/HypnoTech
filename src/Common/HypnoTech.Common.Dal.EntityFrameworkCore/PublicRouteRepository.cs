using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dal.Routing;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Common.Dal.EntityFrameworkCore;

public static class RouteModelExtensions
{
    public static void AddHypnoTechPublicRoutes(this ModelBuilder model)
    {
        var table = model.Entity<RouteSnapshot>();
        table.ToTable("publicRoutes");
        table.HasKey(row => row.Scope);
        table.Property(row => row.Scope).HasMaxLength(400).ValueGeneratedNever();
        table.Property(row => row.Data).IsRequired();
        table.Property(row => row.Version).IsConcurrencyToken();
    }
}

public sealed class PublicRouteRepository(IHypnoTechDbContextFactory factory) : IPublicRouteRepository
{
    public async Task<RouteSnapshot> ReadAsync(string scope, CancellationToken cancellationToken = default)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<RouteSnapshot>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Scope == scope, cancellationToken)
            ?? RouteSnapshot.Empty(scope);
    }

    public async Task<bool> TryReplaceAsync(RouteSnapshot next, CancellationToken cancellationToken = default)
    {
        await using var context = await factory.CreateDbContextAsync(cancellationToken);
        var updated = next with { Version = next.Version + 1 };
        if (next.Version == 0)
        {
            context.Add(updated with { Data = updated.Data ?? "[]" });
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateException)
            {
                if ((await ReadAsync(next.Scope, cancellationToken)).Version == 0)
                {
                    throw;
                }
                return false;
            }
        }

        return await context.Set<RouteSnapshot>()
            .Where(row => row.Scope == next.Scope && row.Version == next.Version)
            .ExecuteUpdateAsync(set =>
            {
                set.SetProperty(row => row.Version, updated.Version)
                    .SetProperty(row => row.Pending, updated.Pending);
                if (updated.Data != null)
                {
                    set.SetProperty(row => row.Data, updated.Data);
                }
            }, cancellationToken) == 1;
    }
}
