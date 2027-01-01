using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.MailingLists;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace HypnoTech.Common.Dal.MongoDb.Repositories;

public sealed class MailingListRepository : BaseMongoRepository, IMailingListRepository
{
    private readonly IMongoCollection<MailingListSubscriber> _subscribers;

    public MailingListRepository(IOptions<MongoOptions> options) : base(options, "mailingListSubscribers")
    {
        _subscribers = Database.GetCollection<MailingListSubscriber>(Collection.CollectionNamespace.CollectionName);
    }

    public async Task AddAsync(MailingListSubscriber subscriber, CancellationToken cancellationToken = default)
    {
        try
        {
            await _subscribers.InsertOneAsync(subscriber, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // A repeat purchase leaves the original consent and unsubscribe link intact.
        }
    }

    public Task<MailingListSubscriber> FindAsync(string scope, string token, CancellationToken cancellationToken = default) =>
        _subscribers.Find(row => row.Scope == scope && row.UnsubscribeToken == token)
            .SingleOrDefaultAsync(cancellationToken);

    public Task RemoveAsync(string scope, string token, CancellationToken cancellationToken = default) =>
        _subscribers.DeleteOneAsync(row => row.Scope == scope && row.UnsubscribeToken == token, cancellationToken);

    public Task<long> CountAsync(string scope, CancellationToken cancellationToken = default) =>
        _subscribers.CountDocumentsAsync(row => row.Scope == scope, cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<MailingListSubscriber>> SearchAsync(
        string scope, string term, int skip, int take, CancellationToken cancellationToken = default)
    {
        var filters = Builders<MailingListSubscriber>.Filter;
        var filter = filters.Eq(row => row.Scope, scope);
        if (!string.IsNullOrEmpty(term))
        {
            filter &= filters.Regex(row => row.Email, new BsonRegularExpression(Regex.Escape(term)));
        }
        return await _subscribers.Find(filter).SortBy(row => row.Email)
            .Skip(skip).Limit(take).ToListAsync(cancellationToken);
    }
}
