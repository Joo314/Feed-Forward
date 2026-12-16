namespace FeedForward.DAL.Entities;

/// <summary>Fee and timer settings; a new row per change (BR-04). Insert only. Table: FeeSettings.</summary>
public class FeeSetting
{
    public int Id { get; set; }
    public decimal DeliveryPercent { get; set; }
    public decimal PlatformPercent { get; set; }
    public decimal GatewayPercent { get; set; }
    public decimal GatewayFixed { get; set; }
    // Delivery by distance (owner decision 2026-12-16): points = base + per-km × road km, kept between min and max;
    // the donor pays points × PointValue and the provider earns the same points after the photo is approved.
    public int DeliveryBasePoints { get; set; }
    public decimal DeliveryPointsPerKm { get; set; }
    public int DeliveryMinPoints { get; set; }
    public int DeliveryMaxPoints { get; set; }
    public decimal PointValue { get; set; }
    public int MaxReassignAttempts { get; set; }
    public int PaymentTimeoutMin { get; set; }
    public int AcceptTimeoutMin { get; set; }
    public int PickupTimeoutMin { get; set; }
    public int DeliveryTimeoutMin { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public int? CreatedByAdminId { get; set; }

    // Navigation properties
    public User? CreatedByAdmin { get; set; }
}
