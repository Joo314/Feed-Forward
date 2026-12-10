using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IDeviceTokenRepository : IGenericRepository<DeviceToken>
{
    Task<DeviceToken?> GetByTokenAsync(string token);
    Task<List<string>> GetTokensAsync(int userId);
    Task<int> DeleteTokensAsync(IReadOnlyCollection<string> tokens);
}
