using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class DeviceTokenRepository : GenericRepository<DeviceToken>, IDeviceTokenRepository
{
    public DeviceTokenRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<DeviceToken?> GetByTokenAsync(string token) => await _dbSet.FirstOrDefaultAsync(t => t.Token == token);

    public async Task<List<string>> GetTokensAsync(int userId) =>
        await _dbSet.AsNoTracking().Where(t => t.UserId == userId).Select(t => t.Token).ToListAsync();

    // Tokens FCM reported as no longer registered.
    public async Task<int> DeleteTokensAsync(IReadOnlyCollection<string> tokens) =>
        await _dbSet.Where(t => tokens.Contains(t.Token)).ExecuteDeleteAsync();
}
