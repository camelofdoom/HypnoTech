using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Dal.Repositories;

// Only provider-confirmed terminal events may start the unpaid retention clock.
public interface IVerifiedCancellationRepository
{
    Task<bool> TryCancelVerifiedAsync(string paymentId, CancellationToken cancellationToken = default);
}
