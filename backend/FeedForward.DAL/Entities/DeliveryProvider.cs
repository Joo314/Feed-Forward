using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Provider profile of a user with Role = DeliveryProvider. Table: DeliveryProviders.</summary>
public class DeliveryProvider
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public VehicleType VehicleType { get; set; }
    public bool LocationConsent { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; }
    public string? ReviewNote { get; set; }
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
    public string? PayoutWallet { get; set; }
    public WalletIssuer? PayoutIssuer { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
}
