using FeedForward.BLL.DTOs.Admin;

namespace FeedForward.BLL.Interfaces;

// FR-21 / BR-04: insert-only settings; the latest row with EffectiveFrom <= now is current.
public interface ISettingsService
{
    Task<FeeSettingsResponse> GetFeesAsync();
    Task<FeeSettingsResponse> SaveFeesAsync(int adminId, FeeSettingsRequest request);
    Task<RecommendationSettingsResponse> GetRecommendationAsync();
    Task<RecommendationSettingsResponse> SaveRecommendationAsync(int adminId, RecommendationSettingsRequest request);
}
