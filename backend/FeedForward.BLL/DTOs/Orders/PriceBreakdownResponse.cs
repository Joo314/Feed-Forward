namespace FeedForward.BLL.DTOs.Orders;

// FR-11: what the donor pays and where it goes.
public class PriceBreakdownResponse
{
    public decimal MealsTotal { get; set; }
    public decimal DeliveryShare { get; set; }
    // Delivery by distance: road km from the restaurant to the drop-off area (null = no area) and the provider's points.
    public decimal? DistanceKm { get; set; }
    public int DeliveryPoints { get; set; }
    public decimal PlatformShare { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal TotalAmount { get; set; }
}
