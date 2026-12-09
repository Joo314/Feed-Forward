using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IRefreshTokenRepository : IGenericRepository<RefreshToken>
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash);
    Task<List<RefreshToken>> GetActiveByUserAsync(int userId);
}
