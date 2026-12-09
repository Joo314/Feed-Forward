using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.Interfaces;

public interface IHealthService
{
    Task<HealthResponse> CheckAsync();
}
