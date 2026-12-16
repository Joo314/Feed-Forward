using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Deliveries;

// FR-15.1: pickup information only, never donor data.
public class OfferedOrderResponse
{
    public int OrderId { get; set; }
    public OrderStatus Status { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public string RestaurantAddress { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public List<PickupItemResponse> Items { get; set; } = new();
    public DateTimeOffset PickupUntil { get; set; }
    public decimal DeliveryShare { get; set; }
    // Delivery by distance: the points the provider earns and the road km to the drop-off area (null = no area).
    public int DeliveryPoints { get; set; }
    public decimal? DistanceKm { get; set; }
    public DateTimeOffset OfferedSince { get; set; }
}
