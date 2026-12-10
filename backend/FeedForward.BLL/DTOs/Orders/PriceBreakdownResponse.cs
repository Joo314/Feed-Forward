namespace FeedForward.BLL.DTOs.Orders;

// FR-11: what the donor pays and where it goes.
public class PriceBreakdownResponse
{
    public decimal MealsTotal { get; set; }
    public decimal DeliveryShare { get; set; }
    public decimal PlatformShare { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal TotalAmount { get; set; }
}
