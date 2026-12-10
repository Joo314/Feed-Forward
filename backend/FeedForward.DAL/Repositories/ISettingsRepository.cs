using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

// Current settings rows (BR-04): the latest EffectiveFrom <= now.
public interface ISettingsRepository
{
    Task<FeeSetting> GetCurrentFeesAsync(DateTimeOffset now);
    Task<RecommendationSetting> GetCurrentRecommendationAsync(DateTimeOffset now);
    Task<bool> RecommendationEventMatchesAsync(int eventId, int donorId, int restaurantId);
}
