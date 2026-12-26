using System.Text.Json;

namespace FeedForward.DAL.External.Ai;

// One entry of GET /models, in the shape of the ModelVersions table (FR-31).
public record AiModelInfo(string? ModelType, string? Version, string? ArtifactUri, string? TrainingPeriod, JsonElement? Metrics);
