using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Funds;

// The split (BR-16) and the Paymob page to pay it.
public class RestaurantDonationResponse
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal DeliveryAmount { get; set; }
    public decimal PlatformAmount { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal MealsAmount { get; set; }
    public PaymentStatus Status { get; set; }
    public string PaymentUrl { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
