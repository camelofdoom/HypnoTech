using HypnoTech.Common.Dtos.Requests;
using HypnoTech.Common.Dtos.Responses;
using HypnoTech.Ecommerce.Models;
using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Dal.Repositories
{
    public interface IOrderRepository
    {
        Task SaveOrderAsync(Order order, CancellationToken cancellationToken = default);
        // Only the caller that transitions CREATED to COMPLETE receives the order to fulfil.
        // Duplicate callbacks and terminal orders return null.
        Task<Order> CompleteOrderAsync(PaymentCompletion completion, CancellationToken cancellationToken = default);
        Task CancelOrderAsync(string paymentId, CancellationToken cancellationToken = default);
        // True only for the caller that changed CREATED to CANCELLED. Legacy implementations
        // still cancel, but cannot confirm ownership of the transition for metrics.
        async Task<bool> TryCancelOrderAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            await CancelOrderAsync(paymentId, cancellationToken);
            return false;
        }

        Task<PagedListResponse<Order>> GetOrdersAsync(PagedRequest request, CancellationToken cancellationToken = default);
        Task<Order> GetOrderAsync(string paymentId, CancellationToken cancellationToken = default);
        Task<Order> MarkAsShippedAsync(string paymentId, CancellationToken cancellationToken = default);
    }
}
