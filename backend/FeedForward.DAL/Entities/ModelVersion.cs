using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Every trained or rule-based model in use (FR-31). Table: ModelVersions.</summary>
public class ModelVersion
{
    public int Id { get; set; }
    public ModelType ModelType { get; set; }
    public string Version { get; set; } = string.Empty;
    public string ArtifactUri { get; set; } = string.Empty;
    public string TrainingPeriod { get; set; } = string.Empty;
    public string Metrics { get; set; } = string.Empty;
    public DateTimeOffset ActivatedAt { get; set; }
}
