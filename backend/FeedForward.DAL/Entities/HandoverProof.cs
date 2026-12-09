using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Every handover photo attempt is kept; only one per delivery is accepted. Table: HandoverProofs.</summary>
public class HandoverProof
{
    public int Id { get; set; }
    public int DeliveryId { get; set; }
    public int AttemptNo { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string StoragePublicId { get; set; } = string.Empty;
    public ProofStatus Status { get; set; }
    public DateTimeOffset TakenAt { get; set; }
    public int? ReviewedByAdminId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }

    // Navigation properties
    public Delivery Delivery { get; set; } = null!;
    public User? ReviewedByAdmin { get; set; }
    public ICollection<ProofCheck> ProofChecks { get; set; } = new List<ProofCheck>();
}
