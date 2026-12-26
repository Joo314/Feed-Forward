using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class DeliveryRepository : GenericRepository<Delivery>, IDeliveryRepository
{
    public DeliveryRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<Delivery?> GetWithOrderAsync(int deliveryId) =>
        await _dbSet
            .Include(d => d.Provider).ThenInclude(p => p.User)
            .Include(d => d.Order).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(d => d.Order).ThenInclude(o => o.Restaurant)
            .Include(d => d.Order).ThenInclude(o => o.Donor)
            .Include(d => d.Order).ThenInclude(o => o.Donation).ThenInclude(d => d!.Orders)
            .AsSplitQuery()
            .FirstOrDefaultAsync(d => d.Id == deliveryId);

    public async Task<PageData<Delivery>> GetProviderPageAsync(int providerId, DeliveryStatus? status, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking().Where(d => d.ProviderId == providerId);
        if (status.HasValue)
            query = query.Where(d => d.Status == status.Value);

        return await query
            .Include(d => d.Order).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Meal)
            .Include(d => d.Order).ThenInclude(o => o.Restaurant)
            .OrderByDescending(d => d.AssignedAt).ThenByDescending(d => d.Id)
            .AsSplitQuery()
            .ToPageAsync(page, pageSize);
    }

    public async Task<Dictionary<int, ProviderDeliveryStats>> GetStatsAsync(IReadOnlyCollection<int> providerIds, DateTimeOffset upTo)
    {
        var rows = await _dbSet.AsNoTracking()
            .Where(d => providerIds.Contains(d.ProviderId) && d.AssignedAt <= upTo)
            .GroupBy(d => d.ProviderId)
            .Select(g => new
            {
                ProviderId = g.Key,
                Active = g.Count(d => d.Status == DeliveryStatus.Active),
                Completed = g.Count(d => d.Status == DeliveryStatus.Completed),
                Failed = g.Count(d => d.Status == DeliveryStatus.Failed),
                Expired = g.Count(d => d.Status == DeliveryStatus.Expired)
            })
            .ToListAsync();

        return rows.ToDictionary(r => r.ProviderId, r => new ProviderDeliveryStats(r.Active, r.Completed, r.Failed, r.Expired));
    }

    public async Task<int> CountPhotoAttemptsAsync(int deliveryId) =>
        await _dbContext.Set<HandoverProof>().CountAsync(p => p.DeliveryId == deliveryId);

    public async Task<PageData<Delivery>> GetEarnedPageAsync(int providerId, int page, int pageSize) =>
        await Earned(providerId)
            .Include(d => d.Order).ThenInclude(o => o.Restaurant)
            .OrderByDescending(d => d.DeliveredAt).ThenByDescending(d => d.Id)
            .ToPageAsync(page, pageSize);

    public async Task<decimal> GetEarnedTotalAsync(int providerId) =>
        await Earned(providerId).SumAsync(d => (decimal?)d.Order.DeliveryShare) ?? 0m;

    private IQueryable<Delivery> Earned(int providerId) =>
        _dbSet.AsNoTracking().Where(d => d.ProviderId == providerId && d.Status == DeliveryStatus.Completed
                                         && (d.Order.Status == OrderStatus.Delivered || d.Order.Status == OrderStatus.UnderReview));
}
