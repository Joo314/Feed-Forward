namespace FeedForward.BLL.DTOs.Orders;

// GET /orders/delivery-quote: the delivery fee from a restaurant to a drop-off area (points × point value).
public class DeliveryQuoteResponse
{
    public int RestaurantId { get; set; }
    public int? AreaId { get; set; }
    public decimal? DistanceKm { get; set; }
    public int DeliveryPoints { get; set; }
    public decimal PointValue { get; set; }
    public decimal DeliveryFee { get; set; }
}
