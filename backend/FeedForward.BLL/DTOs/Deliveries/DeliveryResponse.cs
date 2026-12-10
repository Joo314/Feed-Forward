using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Deliveries;

public class DeliveryResponse
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int AttemptNo { get; set; }
    public DeliveryStatus Status { get; set; }
    public OrderStatus OrderStatus { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public string RestaurantAddress { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public List<PickupItemResponse> Items { get; set; } = new();
    public DateTimeOffset PickupUntil { get; set; }
    public decimal DeliveryShare { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string? FailureReason { get; set; }
}
