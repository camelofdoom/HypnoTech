using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Dal.Retention;
using HypnoTech.Ecommerce.Models;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace HypnoTech.Ecommerce.Dal.MongoDb.Repositories
{
    public class DownloadCodeRepository : BaseMongoRepository, IDownloadCodeRepository
    {
        private readonly OrderRetentionOptions _retention;

        public DownloadCodeRepository(IOptions<MongoOptions> config, OrderRetentionOptions retention)
            : this(config) => _retention = retention;

        public DownloadCodeRepository(IOptions<MongoOptions> config) : base(config, "downloadcodes")
        {
        }

        public async Task<AssignDownloadCodesResponse> AssignDownloadCodesAsync(
            Order order,
            CancellationToken cancellationToken = default)
        {
            var assigned = new List<AssignedDownloadCode>();
            var expired = new List<string>();
            foreach (var id in order.DownloadCodeIds.Distinct())
            {
                var result = await AssignAsync(id, order.EmailAddress, order.AssignmentGroup, cancellationToken);
                if (result == null)
                {
                    continue;
                }
                assigned.Add(result.Value.Assigned);
                if (result.Value.Exhausted)
                {
                    expired.Add(result.Value.Assigned.Name);
                }
            }

            return new AssignDownloadCodesResponse { AssignedDownloadCodes = assigned, ExpiredCollections = expired };
        }

        public async Task<List<DownloadCodeCollection>> GetAllCodeCollectionsAsync(CancellationToken cancellationToken = default) =>
            (await GetAllAsync<DownloadCodeCollection>(cancellationToken: cancellationToken)).ToList();

        public async Task AddCodeCollectionAsync(DownloadCodeCollection codes, CancellationToken cancellationToken = default)
        {
            codes.Id = ObjectId.GenerateNewId().ToString();
            await Collection.InsertOneAsync(
                codes.ToBsonDocument(),
                cancellationToken: cancellationToken);
        }

        public Task<DownloadCodeCollection> GetDownloadCodeCollectionAsync(string id, CancellationToken cancellationToken = default) =>
            GetByObjectIdAsync<DownloadCodeCollection>(id, cancellationToken);

        public async Task<string> AssignDownloadCodeAsync(
            string collectionId,
            string emailAddress,
            CancellationToken cancellationToken = default)
        {
            return (await AssignAsync(collectionId, emailAddress, null, cancellationToken))?.Assigned.Code ?? string.Empty;
        }

        private async Task<(AssignedDownloadCode Assigned, bool Exhausted)?> AssignAsync(
            string collectionId, string email, string group, CancellationToken cancellationToken)
        {
            // Claim only the first available element. Replacing the collection could resurrect a redacted email.
            var free = new BsonDocument
            {
                { "assignedto", new BsonDocument("$in", new BsonArray { BsonNull.Value, "" }) },
                { "assignedAtUtc", BsonNull.Value }
            };
            var filter = new BsonDocument
            {
                { "_id", new ObjectId(collectionId) }, { "codes", new BsonDocument("$elemMatch", free) }
            };
            var update = Builders<BsonDocument>.Update.Set("codes.$.assignedto", email);
            if (_retention != null)
            {
                update = update.Set("codes.$.assignedAtUtc", _retention.Clock.GetUtcNow().UtcDateTime);
            }
            if (group != null)
            {
                update = update.Set("codes.$.assignmentGroup", group);
            }
            var previous = await Collection.FindOneAndUpdateAsync(filter, update, cancellationToken: cancellationToken);
            if (previous == null)
            {
                return null;
            }
            var collection = BsonSerializer.Deserialize<DownloadCodeCollection>(previous);
            return (new AssignedDownloadCode
            {
                Code = collection.Codes.First(c => !c.Assigned).Code,
                Name = collection.Name,
                RedemptionUrl = collection.RedemptionUrl
            }, collection.UnusedCodes == 1);
        }
    }
}
