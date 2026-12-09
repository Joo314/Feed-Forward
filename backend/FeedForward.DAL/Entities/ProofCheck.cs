using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>AI check of one handover photo attempt. Insert only. Table: ProofChecks.</summary>
public class ProofCheck
{
    public int Id { get; set; }
    public int ProofId { get; set; }
    public int? ModelVersionId { get; set; }
    public ProofCheckStatus Status { get; set; }
    public decimal FaceScore { get; set; }
    public decimal HandScore { get; set; }
    public decimal PackageScore { get; set; }
    public bool DuplicateFlag { get; set; }
    public string? Reasons { get; set; }
    public int HandsCount { get; set; }
    public string PerceptualHash { get; set; } = string.Empty;
    public bool QualityOk { get; set; }
    public DateTimeOffset CheckedAt { get; set; }

    // Navigation properties
    public HandoverProof Proof { get; set; } = null!;
    public ModelVersion? ModelVersion { get; set; }
}
