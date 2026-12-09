using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>One row per delivery attempt; AttemptNo grows on reassignment. Table: Deliveries.</summary>
public class Delivery
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProviderId { get; set; }
    public int AttemptNo { get; set; }
    public DeliveryStatus Status { get; set; }
    public decimal? OfferLatitude { get; set; }
    public decimal? OfferLongitude { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string? FailureReason { get; set; }
    public string? CaptureTokenHash { get; set; }
    public DateTimeOffset? CaptureTokenExpiresAt { get; set; }

    // Navigation properties
    public Order Order { get; set; } = null!;
    public DeliveryProvider Provider { get; set; } = null!;
    public ICollection<HandoverProof> HandoverProofs { get; set; } = new List<HandoverProof>();
}
