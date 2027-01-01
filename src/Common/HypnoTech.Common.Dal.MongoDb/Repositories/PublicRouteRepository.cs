using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dal.Routing;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace HypnoTech.Common.Dal.MongoDb.Repositories;

public sealed class PublicRouteRepository(IOptions<MongoOptions> options)
    : BaseMongoRepository(options, "publicRoutes"), IPublicRouteRepository
{
    public async Task<RouteSnapshot> ReadAsync(string scope, CancellationToken cancellationToken = default)
    {
        var doc = await Collection.Find(new BsonDocument("_id", scope)).FirstOrDefaultAsync(cancellationToken);
        return doc == null ? RouteSnapshot.Empty(scope) :
            new(scope, doc["version"].AsInt64, doc["pending"].AsBoolean, doc["data"].AsString);
    }

    public async Task<bool> TryReplaceAsync(RouteSnapshot next, CancellationToken cancellationToken = default)
    {
        var doc = new BsonDocument { { "version", next.Version + 1 }, { "pending", next.Pending } };
        if (next.Data != null)
        {
            doc["data"] = next.Data;
        }
        if (next.Version == 0)
        {
            doc["_id"] = next.Scope;
            doc["data"] = next.Data ?? "[]";
            try
            {
                await Collection.InsertOneAsync(doc, cancellationToken: cancellationToken);
                return true;
            }
            catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                return false;
            }
        }

        var filter = new BsonDocument { { "_id", next.Scope }, { "version", next.Version } };
        var result = await Collection.UpdateOneAsync(filter, new BsonDocument("$set", doc), cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }
}
