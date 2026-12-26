using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-31, BR-19: every stored AI output points to the model version that produced it.
public class ModelVersionService : IModelVersionService
{
    private readonly IModelVersionRepository _repository;
    private readonly IAiModelClient _client;

    public ModelVersionService(IModelVersionRepository repository, IAiModelClient client)
    {
        _repository = repository;
        _client = client;
    }

    public async Task<ModelVersion> ResolveAsync(ModelType modelType, string version)
    {
        var known = await _repository.FindAsync(modelType, version);
        if (known != null)
            return known;

        // The details come from GET /models; without them the version alone is still recorded.
        var info = (await _client.GetModelsAsync())?.FirstOrDefault(m => m.ModelType == modelType.ToString() && m.Version == version);
        var added = new ModelVersion
        {
            ModelType = modelType,
            Version = version,
            ArtifactUri = Fit(info?.ArtifactUri, 500),
            TrainingPeriod = Fit(info?.TrainingPeriod, 50),
            Metrics = info?.Metrics?.GetRawText() ?? "{}",
            ActivatedAt = DateTimeOffset.UtcNow
        };
        _repository.Add(added);
        return added;
    }

    private static string Fit(string? text, int max) =>
        string.IsNullOrWhiteSpace(text) ? "unknown" : text.Length > max ? text[..max] : text;
}
