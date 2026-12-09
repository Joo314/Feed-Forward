using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

public class HealthService : IHealthService
{
    private readonly IHealthRepository _healthRepository;

    public HealthService(IHealthRepository healthRepository) => _healthRepository = healthRepository;

    public async Task<HealthResponse> CheckAsync()
    {
        var databaseUp = await _healthRepository.CanConnectAsync();
        return new HealthResponse
        {
            Status = databaseUp ? "Healthy" : "Unhealthy",
            Database = databaseUp ? "Up" : "Down",
            CheckedAt = DateTimeOffset.UtcNow
        };
    }
}
