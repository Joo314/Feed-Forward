using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>One order = one restaurant (BR-01); a child of a Donation when multi-restaurant. Table: Orders.</summary>
public class Order
{
    public int Id { get; set; }
    public int? DonorId { get; set; }
    public int? DonationId { get; set; }
    public int RestaurantId { get; set; }
    public OrderSource Source { get; set; }
    public OrderStatus Status { get; set; }
    public decimal MealsTotal { get; set; }
    public decimal DeliveryPercent { get; set; }
    public decimal PlatformPercent { get; set; }
    public decimal GatewayPercent { get; set; }
    public decimal GatewayFixed { get; set; }
    public decimal DeliveryShare { get; set; }
    // Delivery by distance: the drop-off area the donor chose, the road distance from the restaurant,
    // and the provider's points (snapshot, BR-03). DeliveryShare = DeliveryPoints × PointValue.
    public int? DropoffAreaId { get; set; }
    public decimal? DistanceKm { get; set; }
    public int DeliveryPoints { get; set; }
    public decimal PointValue { get; set; }
    public decimal PlatformShare { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal TotalAmount { get; set; }
    // The donor's choice at checkout (owner decision 2026-12-25). True: delivery notifications, and a refund if the order fails.
    // False: no delivery steps, and the money of a failed order stays with the platform for another donation.
    public bool TrackDelivery { get; set; } = true;
    // Set when a failed order's money stayed with the platform (TrackDelivery = false) instead of being refunded.
    public DateTimeOffset? KeptByPlatformAt { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset? ReadyAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public byte[] RowVersion { get; set; } = null!;

    // Navigation properties
    public User? Donor { get; set; }
    public Donation? Donation { get; set; }
    public Restaurant Restaurant { get; set; } = null!;
    public Area? DropoffArea { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<Delivery> Deliveries { get; set; } = new List<Delivery>();
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}
