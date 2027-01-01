using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Ecommerce.Dal.EntityFrameworkCore;

public sealed class OrderRetentionRepository(IHypnoTechDbContextFactory factory) : IOrderRetentionRepository
{
    public async Task<IReadOnlyList<Order>> ReadOrdersAsync(string after, int take, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<Order>().AsNoTracking();
        if (after != null)
        {
            query = query.Where(o => o.PaymentId.CompareTo(after) > 0);
        }
        return await query.OrderBy(o => o.PaymentId).Take(take).Select(o => new Order
        {
            PaymentId = o.PaymentId,
            Status = o.Status,
            DateTime = o.DateTime,
            SaleId = o.SaleId,
            ShippedAtUtc = o.ShippedAtUtc,
            CancelledAtUtc = o.CancelledAtUtc,
            RedactedAtUtc = o.RedactedAtUtc,
            RetentionHold = o.RetentionHold,
            PromotionReservationId = o.PromotionReservationId,
            AssignmentGroup = o.AssignmentGroup
        }).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DownloadCodeCollection>> ReadCodesAsync(string after, int take,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<DownloadCodeCollection>().AsNoTracking();
        if (after != null)
        {
            query = query.Where(c => c.Id.CompareTo(after) > 0);
        }
        return await query.OrderBy(c => c.Id).Take(take).Include(c => c.Codes).ToListAsync(cancellationToken);
    }

    public async Task<bool> SetHoldAsync(string paymentId, bool held, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Set<Order>().Where(o => o.PaymentId == paymentId)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.RetentionHold, held), cancellationToken) == 1;
    }

    public async Task<bool> HasReservationAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Set<PromotionReservation>().AnyAsync(r => r.ReservationId == reservationId, cancellationToken);
    }

    public async Task<bool> HasRecipientsAsync(string group, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Set<DownloadCodeCollection>().AnyAsync(c => c.Codes.Any(d => d.AssignmentGroup == group),
            cancellationToken);
    }

    public async Task<bool> CanClearRecipientAsync(string group, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Set<Order>().AnyAsync(o => o.AssignmentGroup == group && o.Status == "SHIPPED" &&
            o.RetentionHold != true, cancellationToken);
    }

    public async Task<bool> ClearRecipientAsync(string collectionId, DownloadCode code,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var collection = await db.Set<DownloadCodeCollection>().Where(c => c.Id == collectionId)
            .Include(c => c.Codes.Where(d => d.Code == code.Code)).SingleOrDefaultAsync(cancellationToken);
        var current = collection?.Codes.SingleOrDefault();
        if (current == null || current.AssignedAtUtc != code.AssignedAtUtc ||
            current.AssignedTo != code.AssignedTo || current.AssignmentGroup != code.AssignmentGroup)
        {
            return false;
        }
        current.AssignedTo = DownloadCode.RemovedRecipient;
        current.AssignmentGroup = null;
        return await SaveAsync(db, cancellationToken);
    }

    private static Task<Order> UnchangedAsync(DbContext db, Order order, CancellationToken token) =>
        db.Set<Order>().SingleOrDefaultAsync(o => o.PaymentId == order.PaymentId && o.Status == order.Status &&
            o.RetentionHold != true && o.RedactedAtUtc == order.RedactedAtUtc && o.SaleId == order.SaleId &&
            o.ShippedAtUtc == order.ShippedAtUtc && o.CancelledAtUtc == order.CancelledAtUtc, token);

    public async Task<bool> RedactAsync(Order order, DateTime now, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var current = await UnchangedAsync(db, order, cancellationToken);
        if (current == null)
        {
            return false;
        }
        current.RedactedAtUtc = now;
        current.Address = null;
        current.EmailAddress = current.PayerId = current.SaleUrl = current.SaleId = null;
        current.PromotionReservationId = null;
        current.DownloadCodeIds = null;
        return await SaveAsync(db, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Order order, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var current = await UnchangedAsync(db, order, cancellationToken);
        if (current == null)
        {
            return false;
        }
        db.Remove(current);
        return await SaveAsync(db, cancellationToken);
    }

    private static async Task<bool> SaveAsync(DbContext db, CancellationToken token)
    {
        try
        {
            return await db.SaveChangesAsync(token) > 0;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
