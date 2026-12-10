namespace FeedForward.BLL.DTOs.Deliveries;

// POST /orders/{id}/accept. The location is optional and kept only with the provider's consent (BR-06).
public class AcceptOrderRequest
{
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
}
