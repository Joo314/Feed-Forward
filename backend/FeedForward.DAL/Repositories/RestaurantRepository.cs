using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class RestaurantRepository : GenericRepository<Restaurant>, IRestaurantRepository
{
    public RestaurantRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<Restaurant?> GetByUserIdAsync(int userId) =>
        await _dbSet.Include(r => r.User).FirstOrDefaultAsync(r => r.UserId == userId);

    public async Task<Restaurant?> GetWithUserAsync(int restaurantId) =>
        await _dbSet.Include(r => r.User).FirstOrDefaultAsync(r => r.Id == restaurantId);

    public async Task<PageData<Restaurant>> GetApprovedPageAsync(string? search, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking().Where(r => r.ApprovalStatus == ApprovalStatus.Approved && r.User.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(r => r.Name.Contains(search.Trim()));
        return await query.OrderBy(r => r.Name).ThenBy(r => r.Id).ToPageAsync(page, pageSize);
    }
}
