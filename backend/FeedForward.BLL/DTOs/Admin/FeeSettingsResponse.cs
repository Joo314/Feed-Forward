namespace FeedForward.BLL.DTOs.Admin;

public class FeeSettingsResponse
{
    public int Id { get; set; }
    public decimal DeliveryPercent { get; set; }
    public decimal PlatformPercent { get; set; }
    public decimal GatewayPercent { get; set; }
    public decimal GatewayFixed { get; set; }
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
}
