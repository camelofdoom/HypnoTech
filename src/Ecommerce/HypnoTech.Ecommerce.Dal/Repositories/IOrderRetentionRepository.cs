using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Dal.Repositories;

public interface IOrderRetentionRepository
{
    Task<IReadOnlyList<Order>> ReadOrdersAsync(string after, int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DownloadCodeCollection>> ReadCodesAsync(string after, int take, CancellationToken cancellationToken = default);
    Task<bool> SetHoldAsync(string paymentId, bool held, CancellationToken cancellationToken = default);
    Task<bool> HasReservationAsync(string reservationId, CancellationToken cancellationToken = default);
    Task<bool> HasRecipientsAsync(string group, CancellationToken cancellationToken = default);
    Task<bool> CanClearRecipientAsync(string group, CancellationToken cancellationToken = default);
    Task<bool> ClearRecipientAsync(string collectionId, DownloadCode code, CancellationToken cancellationToken = default);
    Task<bool> RedactAsync(Order order, DateTime now, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Order order, CancellationToken cancellationToken = default);
}
