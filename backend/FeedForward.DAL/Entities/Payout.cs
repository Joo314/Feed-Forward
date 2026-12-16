using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Money owed to a restaurant or provider (BR-21). OnHold = paid by the donor but not yet earned (restaurant
/// until pickup); Pending = earned, waiting for transfer (Paymob Payouts, or the admin by hand with a transfer reference).
/// Table: Payouts.</summary>
public class Payout
{
    public int Id { get; set; }
    public PayeeType PayeeType { get; set; }
    public int? RestaurantId { get; set; }
    public int? ProviderId { get; set; }
    public int OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public decimal Amount { get; set; }
    // Provider payouts: the delivery points earned (Amount = Points × the order's PointValue). Null for restaurants.
    public int? Points { get; set; }
    public PayoutStatus Status { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? WalletNumber { get; set; }
    public string? GatewayRef { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }

    // Navigation properties
    public Restaurant? Restaurant { get; set; }
    public DeliveryProvider? Provider { get; set; }
    public Order Order { get; set; } = null!;
    public Delivery? Delivery { get; set; }
}
