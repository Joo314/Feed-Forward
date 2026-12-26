using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class OrderRepository : GenericRepository<Order>, IOrderRepository
{
    public OrderRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<Order?> GetWithDetailsAsync(int orderId) =>
        await _dbSet
            .Include(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(o => o.Restaurant).ThenInclude(r => r.User)
            .Include(o => o.Donor)
            .Include(o => o.Donation).ThenInclude(d => d!.Orders)   // its status follows all its orders
            .Include(o => o.Deliveries).ThenInclude(d => d.Provider).ThenInclude(p => p.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == orderId);

    // A split donation with its orders, ready to be paid, cancelled or shown.
    public async Task<Donation?> GetDonationAsync(int donationId) =>
        await _dbContext.Set<Donation>()
            .Include(d => d.Donor)
            .Include(d => d.Orders).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(d => d.Orders).ThenInclude(o => o.Restaurant).ThenInclude(r => r.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(d => d.Id == donationId);

    public void AddDonation(Donation donation) => _dbContext.Set<Donation>().Add(donation);

    public async Task<PageData<Order>> GetDonorPageAsync(int donorId, OrderStatus? status, int page, int pageSize) =>
        await Listed(_dbSet.Where(o => o.DonorId == donorId), status).ToPageAsync(page, pageSize);

    public async Task<PageData<Order>> GetRestaurantPageAsync(int restaurantId, OrderStatus? status, int page, int pageSize) =>
        await Listed(_dbSet.Where(o => o.RestaurantId == restaurantId), status).ToPageAsync(page, pageSize);

    // Orders now offered to providers (FR-15.1), with what a provider needs for pickup only.
    public async Task<List<Order>> GetOfferedAsync() =>
        await _dbSet.AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(o => o.Restaurant)
            .Where(o => o.Status == OrderStatus.ReadyForPickup || o.Status == OrderStatus.Reassigned)
            .OrderBy(o => o.StatusChangedAt)
            .AsSplitQuery()
            .ToListAsync();

    public async Task<Dictionary<int, int>> CountByRestaurantAsync(IReadOnlyCollection<int> restaurantIds, DateTimeOffset since) =>
        await _dbSet.AsNoTracking()
            .Where(o => restaurantIds.Contains(o.RestaurantId) && o.CreatedAt >= since
                        && o.Status != OrderStatus.PendingPayment && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.RestaurantId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count);

    // Candidates for the BR-07 timers; the service re-checks each rule on the loaded order.
    public async Task<List<int>> GetDueForTimersAsync(DateTimeOffset now, FeeSetting settings)
    {
        var paymentDue = now.AddMinutes(-settings.PaymentTimeoutMin);
        var acceptDue = now.AddMinutes(-settings.AcceptTimeoutMin);
        var pickupDue = now.AddMinutes(-settings.PickupTimeoutMin);
        var deliveryDue = now.AddMinutes(-settings.DeliveryTimeoutMin);

        return await _dbSet.AsNoTracking()
            .Where(o =>
                (o.Status == OrderStatus.PendingPayment && o.StatusChangedAt <= paymentDue)
                || (o.Status == OrderStatus.Paid && o.OrderItems.Min(i => i.Meal.PickupUntil) <= now)
                || ((o.Status == OrderStatus.ReadyForPickup || o.Status == OrderStatus.Reassigned)
                    && (o.StatusChangedAt <= acceptDue || o.OrderItems.Min(i => i.Meal.PickupUntil) <= now || o.AttemptCount >= settings.MaxReassignAttempts))
                || (o.Status == OrderStatus.Assigned
                    && (o.Deliveries.Any(d => d.Status == DeliveryStatus.Active && d.AssignedAt <= pickupDue) || o.OrderItems.Min(i => i.Meal.PickupUntil) <= now))
                || (o.Status == OrderStatus.PickedUp
                    && o.Deliveries.Any(d => d.Status == DeliveryStatus.Active && d.PickedUpAt <= deliveryDue))
                || (o.Status == OrderStatus.Failed && ((o.Source == OrderSource.DonorPurchase && o.KeptByPlatformAt == null)
                    || (o.Source == OrderSource.RestaurantCredit && !o.Deliveries.Any(d => d.PickedUpAt != null)))
                    // A refund waiting for an administrator, or pausing after an outage, is not retried by the timer.
                    && !o.Refunds.Any(r => r.IdempotencyKey.StartsWith("refund-order-")
                                           && (r.Status == RefundStatus.NeedsAdmin || r.NextAttemptAt > now))))
            .OrderBy(o => o.Id)
            .Select(o => o.Id)
            .ToListAsync();
    }

    private static IQueryable<Order> Listed(IQueryable<Order> query, OrderStatus? status)
    {
        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);

        return query.AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(o => o.Restaurant)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .AsSplitQuery();
    }

    public async Task<PageData<Order>> GetAdminPageAsync(OrderStatus? status, int? restaurantId, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize)
    {
        var query = _dbSet.AsQueryable();
        if (restaurantId.HasValue)
            query = query.Where(o => o.RestaurantId == restaurantId.Value);
        if (from.HasValue)
            query = query.Where(o => o.CreatedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(o => o.CreatedAt < to.Value);
        return await Listed(query, status).ToPageAsync(page, pageSize);
    }

    public async Task<Order?> GetAdminDetailsAsync(int orderId) =>
        await _dbSet.AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(o => o.Restaurant).ThenInclude(r => r.User)
            .Include(o => o.Donor)
            .Include(o => o.Deliveries).ThenInclude(d => d.Provider).ThenInclude(p => p.User)
            .Include(o => o.Deliveries).ThenInclude(d => d.HandoverProofs)
            .Include(o => o.Refunds)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == orderId);

    public async Task<(int Orders, decimal Amount)> GetPlatformFundAsync()
    {
        var kept = _dbSet.AsNoTracking().Where(o => o.KeptByPlatformAt != null);
        var count = await kept.CountAsync();
        var received = await kept.SumAsync(o => o.TotalAmount - o.GatewayFee);
        // A provider's debt (negative amount) is not counted: it is not collected yet.
        var owed = await _dbContext.Set<Payout>().AsNoTracking()
            .Where(p => p.Order.KeptByPlatformAt != null && p.Status != PayoutStatus.Cancelled && p.Amount > 0)
            .SumAsync(p => p.Amount);
        return (count, received - owed);
    }
}
