using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IPayoutRepository : IGenericRepository<Payout>
{
    // True when a payout with this key is saved or staged in this request.
    Task<bool> ExistsAsync(string idempotencyKey);

    // Pending payouts due by now, oldest first, with the payee (restaurant / provider and its user).
    Task<List<Payout>> GetDueAsync(DateTimeOffset now, int take);

    Task<Payout?> GetPendingProviderPayoutAsync(int deliveryId);

    Task<PageData<Payout>> GetPageAsync(PayeeType? payeeType, int? restaurantId, int? providerId, PayoutStatus? status, int page, int pageSize);

    // Sum of a payee's payouts with this status.
    Task<decimal> GetTotalAsync(int? restaurantId, int? providerId, PayoutStatus status);
}
