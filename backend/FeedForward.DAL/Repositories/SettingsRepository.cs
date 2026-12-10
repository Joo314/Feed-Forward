using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class SettingsRepository : ISettingsRepository
{
    private readonly AppDbContext _dbContext;

    public SettingsRepository(AppDbContext dbContext) => _dbContext = dbContext;

    public async Task<FeeSetting> GetCurrentFeesAsync(DateTimeOffset now) =>
        await _dbContext.FeeSettings.AsNoTracking().Where(f => f.EffectiveFrom <= now)
            .OrderByDescending(f => f.EffectiveFrom).ThenByDescending(f => f.Id).FirstOrDefaultAsync()
        ?? throw new InvalidOperationException("No FeeSettings row is in effect. Run the seed.");

    public async Task<RecommendationSetting> GetCurrentRecommendationAsync(DateTimeOffset now) =>
        await _dbContext.RecommendationSettings.AsNoTracking().Where(r => r.EffectiveFrom <= now)
            .OrderByDescending(r => r.EffectiveFrom).ThenByDescending(r => r.Id).FirstOrDefaultAsync()
        ?? throw new InvalidOperationException("No RecommendationSettings row is in effect. Run the seed.");

    // An offer shown to this donor for the same restaurant (FR-10.1).
    public async Task<bool> RecommendationEventMatchesAsync(int eventId, int donorId, int restaurantId) =>
        await _dbContext.RecommendationEvents.AsNoTracking()
            .AnyAsync(e => e.Id == eventId && e.RestaurantId == restaurantId && e.Request.DonorId == donorId);
}
