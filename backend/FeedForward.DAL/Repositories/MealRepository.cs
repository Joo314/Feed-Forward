using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class MealRepository : GenericRepository<Meal>, IMealRepository
{
    public MealRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<Meal?> GetWithRestaurantAsync(int mealId) =>
        await _dbSet.Include(m => m.Restaurant).ThenInclude(r => r.User).FirstOrDefaultAsync(m => m.Id == mealId);

    public async Task<List<Meal>> GetByIdsAsync(IReadOnlyCollection<int> mealIds) =>
        await _dbSet.Include(m => m.Restaurant).ThenInclude(r => r.User).Where(m => mealIds.Contains(m.Id)).ToListAsync();

    public async Task<bool> HasOrderItemsAsync(int mealId) =>
        await _dbContext.Set<OrderItem>().AnyAsync(i => i.MealId == mealId);

    // FR-08: only meals a donor can buy now (approved, active restaurant; available; stock left; pickup not over).
    public async Task<PageData<Meal>> SearchAvailableAsync(string? search, int? restaurantId, DateTimeOffset pickupEndsAfter, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking().Include(m => m.Restaurant)
            .Where(m => m.Status == MealStatus.Available && m.QuantityAvailable > 0 && m.PickupUntil >= pickupEndsAfter
                        && m.Restaurant.ApprovalStatus == ApprovalStatus.Approved && m.Restaurant.User.IsActive);

        if (restaurantId.HasValue)
            query = query.Where(m => m.RestaurantId == restaurantId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(m => m.Name.Contains(term) || (m.Description != null && m.Description.Contains(term)) || m.Restaurant.Name.Contains(term));
        }

        return await query.OrderBy(m => m.PickupUntil).ThenBy(m => m.Id).ToPageAsync(page, pageSize);
    }

    public async Task<PageData<Meal>> GetRestaurantPageAsync(int restaurantId, MealStatus? status, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking().Include(m => m.Restaurant).Where(m => m.RestaurantId == restaurantId);
        if (status.HasValue)
            query = query.Where(m => m.Status == status.Value);

        return await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).ToPageAsync(page, pageSize);
    }

    public async Task<List<Meal>> GetCandidatesAsync(DateTimeOffset pickupEndsAfter, int max) =>
        await _dbSet.AsNoTracking().Include(m => m.Restaurant)
            .Where(m => m.Status == MealStatus.Available && m.QuantityAvailable > 0 && m.PickupUntil >= pickupEndsAfter
                        && m.Restaurant.ApprovalStatus == ApprovalStatus.Approved && m.Restaurant.User.IsActive)
            .OrderBy(m => m.PickupUntil).ThenBy(m => m.Id)
            .Take(max)
            .ToListAsync();

    public async Task<List<Meal>> GetPastPickupAsync(DateTimeOffset now) =>
        await _dbSet.Where(m => (m.Status == MealStatus.Available || m.Status == MealStatus.SoldOut) && m.PickupUntil <= now).ToListAsync();
}
