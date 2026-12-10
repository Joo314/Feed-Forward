namespace FeedForward.BLL.DTOs.Admin;

// PUT /admin/settings (FR-21.1): saved as a new FeeSettings row, effective now (BR-04). Old orders keep their snapshot.
public class FeeSettingsRequest
{
    public decimal? DeliveryPercent { get; set; }
    public decimal? PlatformPercent { get; set; }
    public decimal? GatewayPercent { get; set; }
    public decimal? GatewayFixed { get; set; }
    public int? MaxReassignAttempts { get; set; }
    public int? PaymentTimeoutMin { get; set; }
    public int? AcceptTimeoutMin { get; set; }
    public int? PickupTimeoutMin { get; set; }
    public int? DeliveryTimeoutMin { get; set; }
}
