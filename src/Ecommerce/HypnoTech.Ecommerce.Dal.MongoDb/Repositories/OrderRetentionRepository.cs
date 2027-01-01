using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace HypnoTech.Ecommerce.Dal.MongoDb.Repositories;

public sealed class OrderRetentionRepository(IOptions<MongoOptions> options)
    : BaseMongoRepository(options, "orders"), IOrderRetentionRepository
{
    private IMongoCollection<BsonDocument> Codes => Database.GetCollection<BsonDocument>("downloadcodes");

    public async Task<IReadOnlyList<Order>> ReadOrdersAsync(string after, int take, CancellationToken cancellationToken = default)
    {
        var filter = after == null ? new BsonDocument() : new BsonDocument("paymentId", new BsonDocument("$gt", after));
        var page = await Collection.Find(filter).Sort(new BsonDocument("paymentId", 1)).Limit(take)
            .Project(new BsonDocument
            {
                { "paymentId", 1 }, { "status", 1 }, { "createdDate", 1 }, { "saleId", 1 },
                { "shippedAtUtc", 1 }, { "cancelledAtUtc", 1 }, { "redactedAtUtc", 1 },
                { "retentionHold", 1 }, { "promotionReservationId", 1 }, { "assignmentGroup", 1 }
            }).ToListAsync(cancellationToken);
        return page.Select(d => BsonSerializer.Deserialize<Order>(d)).ToList();
    }

    public async Task<IReadOnlyList<DownloadCodeCollection>> ReadCodesAsync(string after, int take,
        CancellationToken cancellationToken = default)
    {
        var filter = after == null ? new BsonDocument() : new BsonDocument("_id", new BsonDocument("$gt", new ObjectId(after)));
        var page = await Codes.Find(filter).Sort(new BsonDocument("_id", 1)).Limit(take).ToListAsync(cancellationToken);
        return page.Select(d => BsonSerializer.Deserialize<DownloadCodeCollection>(d)).ToList();
    }

    public async Task<bool> SetHoldAsync(string paymentId, bool held, CancellationToken cancellationToken = default)
    {
        var result = await Collection.UpdateOneAsync(new BsonDocument("paymentId", paymentId),
            Builders<BsonDocument>.Update.Set("retentionHold", held), cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }

    public Task<bool> HasReservationAsync(string reservationId, CancellationToken cancellationToken = default) =>
        Database.GetCollection<BsonDocument>("promotions").Find(new BsonDocument("reservationIds", reservationId))
            .AnyAsync(cancellationToken);

    public Task<bool> HasRecipientsAsync(string group, CancellationToken cancellationToken = default) =>
        Codes.Find(new BsonDocument("codes.assignmentGroup", group)).AnyAsync(cancellationToken);

    public Task<bool> CanClearRecipientAsync(string group, CancellationToken cancellationToken = default) =>
        Collection.Find(new BsonDocument
        {
            { "assignmentGroup", group }, { "status", "SHIPPED" },
            { "retentionHold", new BsonDocument("$ne", true) }
        }).AnyAsync(cancellationToken);

    public async Task<bool> ClearRecipientAsync(string collectionId, DownloadCode code,
        CancellationToken cancellationToken = default)
    {
        var match = new BsonDocument
        {
            { "code", code.Code }, { "assignedAtUtc", code.AssignedAtUtc.Value },
            { "assignedto", code.AssignedTo }, { "assignmentGroup", BsonValue.Create(code.AssignmentGroup) ?? BsonNull.Value }
        };
        var filter = new BsonDocument
        {
            { "_id", new ObjectId(collectionId) }, { "codes", new BsonDocument("$elemMatch", match) }
        };
        var update = Builders<BsonDocument>.Update.Set("codes.$.assignedto", DownloadCode.RemovedRecipient).Unset("codes.$.assignmentGroup");
        return (await Codes.UpdateOneAsync(filter, update, cancellationToken: cancellationToken)).ModifiedCount == 1;
    }

    private static BsonDocument Unchanged(Order order) => new()
    {
        { "paymentId", order.PaymentId }, { "status", order.Status }, { "retentionHold", new BsonDocument("$ne", true) },
        { "shippedAtUtc", BsonValue.Create(order.ShippedAtUtc) ?? BsonNull.Value },
        { "cancelledAtUtc", BsonValue.Create(order.CancelledAtUtc) ?? BsonNull.Value },
        { "redactedAtUtc", BsonValue.Create(order.RedactedAtUtc) ?? BsonNull.Value },
        { "saleId", BsonValue.Create(order.SaleId) ?? BsonNull.Value }
    };

    public async Task<bool> RedactAsync(Order order, DateTime now, CancellationToken cancellationToken = default)
    {
        var update = Builders<BsonDocument>.Update.Set("redactedAtUtc", now)
            .Unset("address").Unset("emailAddress").Unset("payerId").Unset("saleUrl")
            .Unset("saleId").Unset("promotionReservationId").Unset("downloadCodeIds");
        return (await Collection.UpdateOneAsync(Unchanged(order), update, cancellationToken: cancellationToken)).ModifiedCount == 1;
    }

    public async Task<bool> DeleteAsync(Order order, CancellationToken cancellationToken = default) =>
        (await Collection.DeleteOneAsync(Unchanged(order), cancellationToken)).DeletedCount == 1;
}
