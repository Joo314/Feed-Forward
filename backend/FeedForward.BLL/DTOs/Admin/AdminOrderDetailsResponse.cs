using FeedForward.BLL.DTOs.Orders;

namespace FeedForward.BLL.DTOs.Admin;

// FR-22.1: one order with every delivery attempt and every photo attempt (open a photo with GET /admin/proofs/{id}).
public class AdminOrderDetailsResponse : OrderResponse
{
    public string? DonorName { get; set; }
    public List<AdminDeliveryResponse> Deliveries { get; set; } = new();
    public List<AdminRefundResponse> Refunds { get; set; } = new();
}
