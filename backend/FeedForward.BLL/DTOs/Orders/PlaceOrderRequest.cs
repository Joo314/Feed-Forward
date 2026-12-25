namespace FeedForward.BLL.DTOs.Orders;

// POST /orders (FR-10.1). ExpectedTotal = the total the donor saw; a different total → 409 TOTAL_CHANGED (FR-11).
public class PlaceOrderRequest
{
    public int RestaurantId { get; set; }
    // The drop-off area (Areas); the delivery fee is priced by the road distance to it.
    public int? AreaId { get; set; }
    public List<OrderItemRequest> Items { get; set; } = new();
    public decimal? ExpectedTotal { get; set; }
    public int? RecommendationEventId { get; set; }
}
