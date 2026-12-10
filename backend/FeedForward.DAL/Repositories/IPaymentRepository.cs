using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IPaymentRepository : IGenericRepository<Payment>
{
    Task<Payment?> GetByGatewayOrderIdAsync(string gatewayOrderId);
    Task<Payment?> GetByIdempotencyKeyAsync(string idempotencyKey);
    Task<bool> TransactionRefExistsAsync(string transactionRef);
    Task<Payment?> GetSucceededForOrderAsync(int orderId);
    Task<Refund?> GetRefundByKeyAsync(string idempotencyKey);
    void AddRefund(Refund refund);

    Task<RestaurantDonation?> GetRestaurantDonationAsync(int restaurantDonationId);
    void AddRestaurantDonation(RestaurantDonation donation);
}
