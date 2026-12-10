using FeedForward.BLL.DTOs.Proofs;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Admin;

public class AdminDeliveryResponse
{
    public int Id { get; set; }
    public int AttemptNo { get; set; }
    public int ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderPhone { get; set; } = string.Empty;
    public DeliveryStatus Status { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string? FailureReason { get; set; }
    public List<AdminProofResponse> Proofs { get; set; } = new();
}
