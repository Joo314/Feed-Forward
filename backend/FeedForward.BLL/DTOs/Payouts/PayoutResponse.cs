using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

// One payout (BR-21): OnHold (restaurant, until pickup) → Pending (payable) → Sent (Paymob or a manual transfer). DueAt: provider payouts of donor purchases wait for the 24 h report window.
public class PayoutResponse
{
    public int Id { get; set; }
    public PayeeType PayeeType { get; set; }
    public int? RestaurantId { get; set; }
    public int? ProviderId { get; set; }
    public string PayeeName { get; set; } = string.Empty;
    public int OrderId { get; set; }
    public int? DeliveryId { get; set; }
    public decimal Amount { get; set; }
    public int? Points { get; set; }
    public PayoutStatus Status { get; set; }
    public string? WalletNumber { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}
