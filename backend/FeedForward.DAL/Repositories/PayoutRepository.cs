using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class PayoutRepository : GenericRepository<Payout>, IPayoutRepository
{
    public PayoutRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<bool> ExistsAsync(string idempotencyKey) =>
        _dbSet.Local.Any(p => p.IdempotencyKey == idempotencyKey) || await _dbSet.AnyAsync(p => p.IdempotencyKey == idempotencyKey);

    public async Task<List<Payout>> GetDueAsync(DateTimeOffset now, int take) =>
        await _dbSet
            .Include(p => p.Order)
            .Include(p => p.Restaurant).ThenInclude(r => r!.User)
            .Include(p => p.Provider).ThenInclude(d => d!.User)
            .Where(p => p.Status == PayoutStatus.Pending && p.DueAt <= now && p.Amount > 0)
            .OrderBy(p => p.DueAt).ThenBy(p => p.Id)
            .Take(take)
            .ToListAsync();

    public async Task<Payout?> GetPendingProviderPayoutAsync(int deliveryId) =>
        await _dbSet.FirstOrDefaultAsync(p => p.DeliveryId == deliveryId && p.PayeeType == PayeeType.DeliveryProvider && p.Status == PayoutStatus.Pending);

    public async Task<Payout?> GetByKeyAsync(string idempotencyKey) =>
        _dbSet.Local.FirstOrDefault(p => p.IdempotencyKey == idempotencyKey)
        ?? await _dbSet.FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey);

    public async Task<Payout?> GetRestaurantPayoutAsync(int orderId) =>
        _dbSet.Local.FirstOrDefault(p => p.OrderId == orderId && p.PayeeType == PayeeType.Restaurant)
        ?? await _dbSet.FirstOrDefaultAsync(p => p.OrderId == orderId && p.PayeeType == PayeeType.Restaurant);

    public async Task<List<Payout>> GetDueForPayeeAsync(PayeeType payeeType, int payeeId, DateTimeOffset now) =>
        await _dbSet
            .Where(p => p.Status == PayoutStatus.Pending && p.DueAt <= now && p.PayeeType == payeeType
                        && (payeeType == PayeeType.Restaurant ? p.RestaurantId == payeeId : p.ProviderId == payeeId)
                        && !(p.PayeeType == PayeeType.DeliveryProvider && p.Order.Status == OrderStatus.UnderReview))
            .OrderBy(p => p.DueAt).ThenBy(p => p.Id)
            .ToListAsync();

    public async Task<List<PayeeBalance>> GetDueBalancesAsync(DateTimeOffset now) =>
        await _dbSet.AsNoTracking()
            .Where(p => p.Status == PayoutStatus.Pending && p.DueAt <= now
                        && !(p.PayeeType == PayeeType.DeliveryProvider && p.Order.Status == OrderStatus.UnderReview))
            .GroupBy(p => new { p.PayeeType, p.RestaurantId, p.ProviderId })
            .Select(g => new PayeeBalance
            {
                PayeeType = g.Key.PayeeType,
                RestaurantId = g.Key.RestaurantId,
                ProviderId = g.Key.ProviderId,
                Amount = g.Sum(p => p.Amount),
                Points = g.Sum(p => p.Points ?? 0),
                Count = g.Count()
            })
            .OrderByDescending(b => b.Amount)
            .ToListAsync();

    public async Task<int> GetPointsAsync(int providerId, PayoutStatus status) =>
        await _dbSet.Where(p => p.Status == status && p.ProviderId == providerId).SumAsync(p => (int?)p.Points) ?? 0;

    public async Task<PageData<Payout>> GetPageAsync(PayeeType? payeeType, int? restaurantId, int? providerId, PayoutStatus? status, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking()
            .Include(p => p.Restaurant)
            .Include(p => p.Provider).ThenInclude(d => d!.User)
            .AsQueryable();
        if (payeeType.HasValue)
            query = query.Where(p => p.PayeeType == payeeType.Value);
        if (restaurantId.HasValue)
            query = query.Where(p => p.RestaurantId == restaurantId.Value);
        if (providerId.HasValue)
            query = query.Where(p => p.ProviderId == providerId.Value);
        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);
        return await query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).ToPageAsync(page, pageSize);
    }

    public async Task<decimal> GetTotalAsync(int? restaurantId, int? providerId, PayoutStatus status) =>
        await _dbSet.Where(p => p.Status == status
                                && (restaurantId == null || p.RestaurantId == restaurantId)
                                && (providerId == null || p.ProviderId == providerId))
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
}
