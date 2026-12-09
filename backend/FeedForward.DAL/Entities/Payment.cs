using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>A gateway payment; exactly one owner (order, donation or restaurant donation). Table: Payments.</summary>
public class Payment
{
    public int Id { get; set; }
    public int? OrderId { get; set; }
    public int? DonationId { get; set; }
    public int? RestaurantDonationId { get; set; }
    public decimal Amount { get; set; }
    public decimal GatewayFee { get; set; }
    public PaymentStatus Status { get; set; }
    public string GatewayOrderId { get; set; } = string.Empty;
    public string? TransactionRef { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    // Navigation properties
    public Order? Order { get; set; }
    public Donation? Donation { get; set; }
    public RestaurantDonation? RestaurantDonation { get; set; }
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}
