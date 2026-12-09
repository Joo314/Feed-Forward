using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

// Reads used only by the startup seed (S2) to stay idempotent.
public interface ISeedRepository
{
    Task<bool> AnyFeeSettingAsync();
    Task<bool> AnyRecommendationSettingAsync();
    Task<bool> AnyAreaAsync();
    Task<bool> AnyModelVersionAsync(ModelType modelType);
}
