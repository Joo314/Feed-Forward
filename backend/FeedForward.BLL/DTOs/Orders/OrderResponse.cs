using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Orders;

public class OrderResponse
{
    public int Id { get; set; }
    // Set on an order of a split donation: it is paid and cancelled through /donations/{id}.
    public int? DonationId { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public OrderSource Source { get; set; }
    public OrderStatus Status { get; set; }
    public List<OrderItemResponse> Items { get; set; } = new();
    public PriceBreakdownResponse Breakdown { get; set; } = new();
    public bool TrackDelivery { get; set; }
    public DateTimeOffset? KeptByPlatformAt { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset? ReadyAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset PickupUntil { get; set; }

    // Only while PendingPayment: after this the order is cancelled and the meals released (BR-05).
    public DateTimeOffset? PaymentExpiresAt { get; set; }
}
