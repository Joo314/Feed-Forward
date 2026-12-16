using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Payouts;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Interfaces;

// BR-21: automatic payouts in two stages. The Add / Cancel methods only stage; the caller saves.
public interface IPayoutService
{
    // Donor payment confirmed: the restaurant's meal value is held (OnHold) until pickup. Once per order.
    Task HoldRestaurantPayoutAsync(Order order, DateTimeOffset now);

    // T10 pickup: the held meal value becomes payable; meal-credit orders (no hold) get a payable payout. Once per order.
    Task AddRestaurantPayoutAsync(Order order, DateTimeOffset now);

    // The order failed before pickup: the held meal value is cancelled (the donor is refunded).
    Task CancelHeldRestaurantPayoutAsync(int orderId);

    // Photo Accepted / ApprovedByAdmin: the provider's DeliveryShare (after the 24 h report window for donor purchases).
    // For restaurant-sent orders the amount is also taken from the restaurant's delivery fund (BR-17). Once per delivery.
    Task AddProviderPayoutAsync(Order order, Delivery delivery, DateTimeOffset now);

    // The provider took the meals but the delivery failed: a debt of the meals' value. Once per delivery.
    Task AddProviderPenaltyAsync(Order order, Delivery delivery, DateTimeOffset now);

    // The admin overturned a rejected photo: the debt is cancelled, or given back if already paid.
    Task ReverseProviderPenaltyAsync(int deliveryId, DateTimeOffset now);

    // Negative = the provider owes the platform (cannot accept orders).
    Task<decimal> GetProviderBalanceAsync(int providerId);

    // Confirmed report: the provider is not paid.
    Task CancelProviderPayoutAsync(int deliveryId);

    // Worker: sends the due payouts. Returns how many were handled.
    Task<int> SendDueAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<EarningsResponse> GetProviderEarningsAsync(int userId, PageRequest request);
    Task<EarningsResponse> GetRestaurantPayoutsAsync(int userId, PageRequest request);
    Task<PayoutWalletResponse> GetWalletAsync(int userId);
    Task<ServiceResult<PayoutWalletResponse>> UpdateWalletAsync(int userId, UpdatePayoutWalletRequest request);

    Task<PagedResult<AdminPayoutResponse>> ListAsync(ListPayoutsRequest request);
    Task<ServiceResult<AdminPayoutResponse>> RetryAsync(int payoutId);

    // Manual settlement (no Paymob Payouts): balances owed now, and marking a payee's due payouts as sent.
    Task<List<PayeeBalanceResponse>> GetDueBalancesAsync();
    Task<ServiceResult<SettlementResponse>> SettleAsync(SettlePayeeRequest request);
}
