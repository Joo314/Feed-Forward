using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class RefreshTokenRepository : GenericRepository<RefreshToken>, IRefreshTokenRepository
{
    public RefreshTokenRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<RefreshToken?> GetByHashAsync(string tokenHash) =>
        await _dbSet.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

    // Not revoked yet (expired ones are revoked too, so a later reuse is still detected).
    public async Task<List<RefreshToken>> GetActiveByUserAsync(int userId) =>
        await _dbSet.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync();
}
