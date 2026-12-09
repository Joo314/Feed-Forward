using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Profiles;

public class DeliveryProviderResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public VehicleType VehicleType { get; set; }
    public bool LocationConsent { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; }
    public string? ReviewNote { get; set; }
    public bool IsFlagged { get; set; }
}
