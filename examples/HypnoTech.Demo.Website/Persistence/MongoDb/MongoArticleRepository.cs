using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

namespace HypnoTech.Demo.Website.Persistence.MongoDb;

internal sealed class MongoArticleRepository : BaseMongoRepository, IArticleRepository
{
    public MongoArticleRepository(IOptions<MongoOptions> options)
        : base(options, "demoArticles")
    {
    }

    public Task<ICollection<Article>> GetAllAsync(CancellationToken cancellationToken = default) =>
        GetAllAsync<Article>(cancellationToken: cancellationToken);

    public Task<Article> GetBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
        GetOneAsync<Article>(new BsonDocument("slug", slug), cancellationToken);
}
