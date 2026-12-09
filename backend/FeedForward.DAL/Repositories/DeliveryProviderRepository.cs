using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class DeliveryProviderRepository : GenericRepository<DeliveryProvider>, IDeliveryProviderRepository
{
    public DeliveryProviderRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<DeliveryProvider?> GetByUserIdAsync(int userId) =>
        await _dbSet.Include(p => p.User).FirstOrDefaultAsync(p => p.UserId == userId);
}
