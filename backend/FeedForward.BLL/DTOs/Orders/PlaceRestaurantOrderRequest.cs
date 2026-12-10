using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Orders;

// POST /restaurants/me/orders (FR-34): meals sent by the restaurant from its meal credit or its own surplus.
public class PlaceRestaurantOrderRequest
{
    public OrderSource? Source { get; set; }
    public List<OrderItemRequest> Items { get; set; } = new();
}
