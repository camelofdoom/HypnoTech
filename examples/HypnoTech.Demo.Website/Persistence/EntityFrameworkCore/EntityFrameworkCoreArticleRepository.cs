using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Demo.Website.Persistence.EntityFrameworkCore;

internal sealed class EntityFrameworkCoreArticleRepository : IArticleRepository
{
    private readonly IHypnoTechDbContextFactory _factory;

    public EntityFrameworkCoreArticleRepository(IHypnoTechDbContextFactory factory)
    {
        _factory = factory;
    }

    public async Task<ICollection<Article>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Article>().AsNoTracking()
            .OrderByDescending(article => article.PublishedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Article> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Set<Article>().AsNoTracking()
            .SingleOrDefaultAsync(article => article.Slug == slug, cancellationToken);
    }
}
