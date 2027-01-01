using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dtos.Requests;
using HypnoTech.Common.Dtos.Responses;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Dal.Retention;
using HypnoTech.Ecommerce.Models;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Ecommerce.Dal.EntityFrameworkCore
{
    public sealed class OrderRepository : IPromotionOrderRepository, IVerifiedCancellationRepository
    {
        private readonly IHypnoTechDbContextFactory _factory;
        private readonly ICountryRepository _countries;

        private readonly OrderRetentionOptions _retention;

        public OrderRepository(IHypnoTechDbContextFactory factory, ICountryRepository countries, OrderRetentionOptions retention)
            : this(factory, countries) => _retention = retention;

        public OrderRepository(
            IHypnoTechDbContextFactory factory,
            ICountryRepository countries)
        {
            _factory = factory;
            _countries = countries;
        }

        public async Task<bool> TryReservePromotionsAsync(string reservationId,
            IReadOnlyCollection<string> promotionIds, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            foreach (var id in promotionIds.Distinct().Order(StringComparer.Ordinal))
            {
                var claimed = await context.Set<Promotion>()
                    .Where(p => p.Id == id && p.Enabled && p.ReservedUses + p.RedeemedUses < p.MaximumTotalUses)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.ReservedUses, p => p.ReservedUses + 1),
                        cancellationToken);
                if (claimed == 0)
                {
                    return false; // Disposing the transaction rolls back any earlier claims.
                }
                context.Add(new PromotionReservation { ReservationId = reservationId, PromotionId = id });
            }
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        public async Task ReleasePromotionsAsync(string reservationId, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await SettleAsync(context, reservationId, false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        private static async Task SettleAsync(DbContext context, string reservationId, bool paid,
            CancellationToken cancellationToken)
        {
            if (reservationId == null)
            {
                return;
            }

            var reservations = context.Set<PromotionReservation>().Where(r => r.ReservationId == reservationId);
            var ids = await reservations.Select(r => r.PromotionId).ToListAsync(cancellationToken);
            if (ids.Count > 0 && await reservations.ExecuteDeleteAsync(cancellationToken) > 0)
            {
                var consumed = paid ? 1 : 0;
                await context.Set<Promotion>().Where(p => ids.Contains(p.Id))
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(p => p.ReservedUses, p => p.ReservedUses - 1)
                        .SetProperty(p => p.RedeemedUses, p => p.RedeemedUses + consumed), cancellationToken);
            }
        }

        public async Task<bool> TryBeginPayPalExecutionAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            return await context.Set<Order>()
                .Where(o => o.PaymentId == paymentId && o.Status == "CREATED" && o.PromotionReservationId != null)
                .ExecuteUpdateAsync(update => update.SetProperty(o => o.Status, "EXECUTING"), cancellationToken) == 1;
        }

        public async Task SaveOrderAsync(Order order, CancellationToken cancellationToken = default)
        {
            order.Address.Country = (await _countries.GetCountryByCodeAsync(
                order.Address.CountryCode,
                cancellationToken)).DisplayText;
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            context.Add(order);
            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Order> CompleteOrderAsync(
            PaymentCompletion completion,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var group = _retention == null ? null : System.Guid.NewGuid().ToString("N");
            var updated = await context.Set<Order>()
                .Where(order => order.PaymentId == completion.PaymentId &&
                    (order.Status == "CREATED" || order.Status == "EXECUTING"))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(order => order.Status, "COMPLETE")
                    .SetProperty(order => order.MailingListConsent, (string)null)
                    .SetProperty(order => order.AssignmentGroup, group)
                    .SetProperty(order => order.PayerId, completion.PayerId)
                    .SetProperty(order => order.SaleId, completion.SaleId)
                    .SetProperty(order => order.SaleUrl, completion.SaleUrl)
                    .SetProperty(order => order.EmailAddress, completion.EmailAddress), cancellationToken);
            if (updated == 0)
            {
                return null;
            }
            var order = await context.Set<Order>().AsNoTracking()
                .SingleAsync(o => o.PaymentId == completion.PaymentId, cancellationToken);
            await SettleAsync(context, order.PromotionReservationId, true, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return order;
        }

        public Task CancelOrderAsync(string paymentId, CancellationToken cancellationToken = default) =>
            TryCancelOrderAsync(paymentId, cancellationToken);

        public Task<bool> TryCancelOrderAsync(string paymentId, CancellationToken cancellationToken = default) =>
            CancelAsync(paymentId, null, cancellationToken);

        public Task<bool> TryCancelVerifiedAsync(string paymentId, CancellationToken cancellationToken = default) =>
            CancelAsync(paymentId, _retention?.Clock.GetUtcNow().UtcDateTime, cancellationToken);

        private async Task<bool> CancelAsync(string paymentId, System.DateTime? verifiedAt, CancellationToken cancellationToken)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var pending = context.Set<Order>().Where(o => o.PaymentId == paymentId);
            var updated = await pending.Where(o => o.Status == "CREATED")
                .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Status, "CANCELLED")
                    .SetProperty(o => o.MailingListConsent, (string)null)
                    .SetProperty(o => o.CancelledAtUtc, verifiedAt), cancellationToken);
            if (updated != 0)
            {
                var reservationId = await pending.Select(o => o.PromotionReservationId).SingleAsync(cancellationToken);
                await SettleAsync(context, reservationId, false, cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return updated != 0;
        }

        public async Task<PagedListResponse<Order>> GetOrdersAsync(
            PagedRequest request,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            var query = context.Set<Order>().AsNoTracking()
                .Where(order => order.Status == "COMPLETE")
                .OrderByDescending(order => order.DateTime);
            var count = await query.CountAsync(cancellationToken);
            return new PagedListResponse<Order>
            {
                CurrentPage = request.Page,
                Items = await query.Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken),
                TotalPages = (int)Math.Ceiling(count / (decimal)request.PageSize)
            };
        }

        public async Task<Order> GetOrderAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            return await context.Set<Order>().AsNoTracking()
                .Include(order => order.Items)
                .SingleOrDefaultAsync(order => order.PaymentId == paymentId, cancellationToken);
        }

        public async Task<Order> MarkAsShippedAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            var now = _retention?.Clock.GetUtcNow().UtcDateTime;
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            var changed = await context.Set<Order>()
                .Where(o => o.PaymentId == paymentId && o.Status == "COMPLETE")
                .ExecuteUpdateAsync(update => update.SetProperty(o => o.Status, "SHIPPED")
                    .SetProperty(o => o.ShippedAtUtc, now), cancellationToken);
            return changed == 1 ? await GetOrderAsync(paymentId, cancellationToken) : null;
        }
    }
}
