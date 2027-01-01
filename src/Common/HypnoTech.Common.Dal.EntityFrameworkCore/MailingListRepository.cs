using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.MailingLists;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Common.Dal.EntityFrameworkCore;

public sealed class MailingListRepository(IHypnoTechDbContextFactory factory) : IMailingListRepository
{
    public async Task AddAsync(MailingListSubscriber subscriber, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Add(subscriber);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (!await db.Set<MailingListSubscriber>().AnyAsync(row => row.Id == subscriber.Id, cancellationToken))
            {
                throw;
            }
        }
    }

    public async Task<MailingListSubscriber> FindAsync(
        string scope, string token, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Set<MailingListSubscriber>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Scope == scope && row.UnsubscribeToken == token, cancellationToken);
    }

    public async Task RemoveAsync(string scope, string token, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Set<MailingListSubscriber>().Where(row => row.Scope == scope && row.UnsubscribeToken == token)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<long> CountAsync(string scope, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Set<MailingListSubscriber>().LongCountAsync(row => row.Scope == scope, cancellationToken);
    }

    public async Task<IReadOnlyList<MailingListSubscriber>> SearchAsync(
        string scope, string term, int skip, int take, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = db.Set<MailingListSubscriber>().AsNoTracking().Where(row => row.Scope == scope);
        if (!string.IsNullOrEmpty(term))
        {
            rows = rows.Where(row => row.Email.Contains(term));
        }
        return await rows.OrderBy(row => row.Email).Skip(skip).Take(take).ToListAsync(cancellationToken);
    }
}
