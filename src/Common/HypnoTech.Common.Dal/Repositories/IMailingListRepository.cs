using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.MailingLists;

namespace HypnoTech.Common.Dal.Repositories;

public interface IMailingListRepository
{
    Task AddAsync(MailingListSubscriber subscriber, CancellationToken cancellationToken = default);

    Task<MailingListSubscriber> FindAsync(string scope, string token, CancellationToken cancellationToken = default);

    Task RemoveAsync(string scope, string token, CancellationToken cancellationToken = default);

    Task<long> CountAsync(string scope, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MailingListSubscriber>> SearchAsync(
        string scope, string term, int skip, int take, CancellationToken cancellationToken = default);
}
