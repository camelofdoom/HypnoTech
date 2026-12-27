using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Routing;

namespace HypnoTech.Common.Dal.Repositories;

public interface IPublicRouteRepository
{
    Task<RouteSnapshot> ReadAsync(string scope, CancellationToken cancellationToken = default);

    /// <summary>Replace only at the supplied version. Version zero means absent. Null data preserves the stored paths.</summary>
    Task<bool> TryReplaceAsync(RouteSnapshot next, CancellationToken cancellationToken = default);
}
