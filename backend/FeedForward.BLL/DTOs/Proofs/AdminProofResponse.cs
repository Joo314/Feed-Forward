using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Proofs;

// FR-27.2: what the admin reviews. ImageUrl (temporary) only in GET /admin/proofs/{id}.
public class AdminProofResponse
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int DeliveryId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public int AttemptNo { get; set; }
    public ProofStatus Status { get; set; }
    public DateTimeOffset TakenAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    // The photo check's opinion (BR-14); null when it did not answer.
    public ProofCheckStatus? AiDecision { get; set; }
    public List<string> AiReasons { get; set; } = new();
    public string? ImageUrl { get; set; }
    public DateTimeOffset? ImageUrlExpiresAt { get; set; }
}
