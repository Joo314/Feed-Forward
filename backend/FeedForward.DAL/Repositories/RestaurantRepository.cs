using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class RestaurantRepository : GenericRepository<Restaurant>, IRestaurantRepository
{
    public RestaurantRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<Restaurant?> GetByUserIdAsync(int userId) =>
        await _dbSet.Include(r => r.User).FirstOrDefaultAsync(r => r.UserId == userId);
}
