using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>"Donate to a restaurant": money split into fund, platform, gateway fee and meal credit. Table: RestaurantDonations.</summary>
public class RestaurantDonation
{
    public int Id { get; set; }
    public int DonorId { get; set; }
    public int RestaurantId { get; set; }
    public decimal Amount { get; set; }
    public decimal DeliveryAmount { get; set; }
    public decimal PlatformAmount { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal MealsAmount { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public User Donor { get; set; } = null!;
    public Restaurant Restaurant { get; set; } = null!;
}
