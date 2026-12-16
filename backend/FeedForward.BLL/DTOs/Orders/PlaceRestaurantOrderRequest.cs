using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Orders;

// POST /restaurants/me/orders (FR-34): meals sent by the restaurant from its meal credit or its own surplus.
public class PlaceRestaurantOrderRequest
{
    public OrderSource? Source { get; set; }
    // Optional drop-off area; without it the delivery is priced at the minimum points.
    public int? AreaId { get; set; }
    public List<OrderItemRequest> Items { get; set; } = new();
}
