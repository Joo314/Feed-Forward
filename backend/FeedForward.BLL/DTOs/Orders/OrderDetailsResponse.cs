namespace FeedForward.BLL.DTOs.Orders;

// GET /orders/{id} (FR-12): status, timeline, the provider once assigned, and whether the photo can be seen (FR-13).
public class OrderDetailsResponse : OrderResponse
{
    public List<OrderTimelineEntry> Timeline { get; set; } = new();
    public OrderProviderResponse? Provider { get; set; }
    public bool ProofAvailable { get; set; }
}
