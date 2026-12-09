using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class SeedRepository : ISeedRepository
{
    private readonly AppDbContext _dbContext;

    public SeedRepository(AppDbContext dbContext) => _dbContext = dbContext;

    public Task<bool> AnyFeeSettingAsync() => _dbContext.FeeSettings.AnyAsync();

    public Task<bool> AnyRecommendationSettingAsync() => _dbContext.RecommendationSettings.AnyAsync();

    public Task<bool> AnyAreaAsync() => _dbContext.Areas.AnyAsync();

    public Task<bool> AnyModelVersionAsync(ModelType modelType) =>
        _dbContext.ModelVersions.AnyAsync(m => m.ModelType == modelType);
}
