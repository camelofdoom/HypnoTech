using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Demo.Website.Persistence.EntityFrameworkCore;

internal sealed class EntityFrameworkCoreArtistRepository : IArtistRepository
{
    private readonly IHypnoTechDbContextFactory _factory;

    public EntityFrameworkCoreArtistRepository(IHypnoTechDbContextFactory factory)
    {
        _factory = factory;
    }

    public async Task<ICollection<Artist>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Artist>().AsNoTracking()
            .OrderBy(artist => artist.Order)
            .ToListAsync(cancellationToken);
    }
}
