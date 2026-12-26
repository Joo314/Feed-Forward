using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IModelVersionRepository : IGenericRepository<ModelVersion>
{
    Task<ModelVersion?> FindAsync(ModelType modelType, string version);
}
