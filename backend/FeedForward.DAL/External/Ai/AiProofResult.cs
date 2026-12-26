using FeedForward.DAL.Enums;

namespace FeedForward.DAL.External.Ai;

// A checked answer of POST /proof/verify.
public record AiProofResult(
    ProofCheckStatus Status,
    IReadOnlyList<string> Reasons,
    decimal FaceScore,
    decimal HandScore,
    decimal PackageScore,
    int HandsCount,
    string PerceptualHash,
    string ModelVersion)
{
    public bool Has(string reason) => Reasons.Contains(reason);

    // The person may be recognised in the photo.
    public bool ShowsFace => Has(AiProofReasons.Face) || Has(AiProofReasons.PossibleFace);
}
