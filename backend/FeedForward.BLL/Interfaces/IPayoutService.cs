using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Payouts;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Interfaces;

// BR-21: automatic payouts in two stages. The Add / Cancel methods only stage; the caller saves.
public interface IPayoutService
{
    // T10 pickup: the restaurant's meal value (donor purchase, meal credit). Once per order.
    Task AddRestaurantPayoutAsync(Order order, DateTimeOffset now);

    // Photo Accepted / ApprovedByAdmin: the provider's DeliveryShare (after the 24 h report window for donor purchases).
    // For restaurant-sent orders the amount is also taken from the restaurant's delivery fund (BR-17). Once per delivery.
    Task AddProviderPayoutAsync(Order order, Delivery delivery, DateTimeOffset now);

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
}
