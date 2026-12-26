using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Interfaces;

public interface IModelVersionService
{
    // FR-31: the ModelVersions row of an AI answer. A version seen for the first time is added (staged, not saved).
    Task<ModelVersion> ResolveAsync(ModelType modelType, string version);
}
