using FeedForward.BLL.DTOs.Orders;

namespace FeedForward.BLL.DTOs.Donations;

public class DonationOrderRequest
{
    public int RestaurantId { get; set; }
    public List<OrderItemRequest> Items { get; set; } = new();
}
