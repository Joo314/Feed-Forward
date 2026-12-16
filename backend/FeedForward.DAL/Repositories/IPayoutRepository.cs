using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IPayoutRepository : IGenericRepository<Payout>
{
    // True when a payout with this key is saved or staged in this request.
    Task<bool> ExistsAsync(string idempotencyKey);

    // Pending positive payouts (penalties are only settled by hand) due by now, oldest first, with the payee (restaurant / provider and its user).
    Task<List<Payout>> GetDueAsync(DateTimeOffset now, int take);

    Task<Payout?> GetPendingProviderPayoutAsync(int deliveryId);

    Task<Payout?> GetByKeyAsync(string idempotencyKey);

    // The restaurant's payout for this order (any status), saved or staged in this request.
    Task<Payout?> GetRestaurantPayoutAsync(int orderId);

    // Manual settlement: a payee's Pending payouts due by now, tracked (a provider's order under review waits).
    Task<List<Payout>> GetDueForPayeeAsync(PayeeType payeeType, int payeeId, DateTimeOffset now);

    // Manual settlement: one row per payee with Pending payouts due by now.
    Task<List<PayeeBalance>> GetDueBalancesAsync(DateTimeOffset now);

    // Sum of a provider's points on payouts with this status.
    Task<int> GetPointsAsync(int providerId, PayoutStatus status);

    Task<PageData<Payout>> GetPageAsync(PayeeType? payeeType, int? restaurantId, int? providerId, PayoutStatus? status, int page, int pageSize);

    // Sum of a payee's payouts with this status.
    Task<decimal> GetTotalAsync(int? restaurantId, int? providerId, PayoutStatus status);
}
