using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

namespace HypnoTech.Demo.Website.Persistence.MongoDb;

internal sealed class MongoEventRepository : BaseMongoRepository, IEventRepository
{
    public MongoEventRepository(IOptions<MongoOptions> options)
        : base(options, "demoEvents")
    {
    }

    public Task<ICollection<Event>> GetAllAsync(CancellationToken cancellationToken = default) =>
        GetAllAsync<Event>(cancellationToken: cancellationToken);

    public Task<Event> GetBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
        GetOneAsync<Event>(new BsonDocument("slug", slug), cancellationToken);
}
