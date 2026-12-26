using FeedForward.BLL.DTOs.Orders;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Donations;

public class DonationResponse
{
    public int Id { get; set; }
    public DonationStatus Status { get; set; }
    public decimal Budget { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<OrderResponse> Orders { get; set; } = new();
}
