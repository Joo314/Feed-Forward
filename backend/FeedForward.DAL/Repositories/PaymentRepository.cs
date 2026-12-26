using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class PaymentRepository : GenericRepository<Payment>, IPaymentRepository
{
    public PaymentRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<Payment?> GetByGatewayOrderIdAsync(string gatewayOrderId) =>
        await _dbSet.Include(p => p.Refunds).FirstOrDefaultAsync(p => p.GatewayOrderId == gatewayOrderId);

    public async Task<Payment?> GetByIdempotencyKeyAsync(string idempotencyKey) =>
        await _dbSet.Include(p => p.Refunds).FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey);

    public async Task<bool> TransactionRefExistsAsync(string transactionRef) =>
        await _dbSet.AnyAsync(p => p.TransactionRef == transactionRef);

    // The payment that paid the order (the first one that succeeded; later duplicates are refunded on arrival).
    // An order of a split donation was paid by the donation's payment.
    public async Task<Payment?> GetSucceededForOrderAsync(int orderId) =>
        await _dbSet.Include(p => p.Refunds)
            .Where(p => (p.OrderId == orderId || p.Donation!.Orders.Any(o => o.Id == orderId)) && p.PaidAt != null
                        && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.PartiallyRefunded || p.Status == PaymentStatus.Refunded))
            .OrderBy(p => p.PaidAt)
            .FirstOrDefaultAsync();

    public async Task<Refund?> GetRefundByKeyAsync(string idempotencyKey) =>
        await _dbContext.Set<Refund>().FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey);

    public void AddRefund(Refund refund) => _dbContext.Set<Refund>().Add(refund);

    public async Task<RestaurantDonation?> GetRestaurantDonationAsync(int restaurantDonationId) =>
        await _dbContext.Set<RestaurantDonation>().FirstOrDefaultAsync(d => d.Id == restaurantDonationId);

    public void AddRestaurantDonation(RestaurantDonation donation) => _dbContext.Set<RestaurantDonation>().Add(donation);
}
