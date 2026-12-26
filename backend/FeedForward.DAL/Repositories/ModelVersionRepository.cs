using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class ModelVersionRepository : GenericRepository<ModelVersion>, IModelVersionRepository
{
    public ModelVersionRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<ModelVersion?> FindAsync(ModelType modelType, string version) =>
        await _dbSet.Where(m => m.ModelType == modelType && m.Version == version).OrderBy(m => m.Id).FirstOrDefaultAsync();
}
