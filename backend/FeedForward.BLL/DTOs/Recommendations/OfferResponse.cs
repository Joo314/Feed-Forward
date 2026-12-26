using FeedForward.BLL.DTOs.Orders;

namespace FeedForward.BLL.DTOs.Recommendations;

// The meals one restaurant gives in an offer or a plan, collected in one pickup window.
public class OfferResponse
{
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public List<OfferItemResponse> Items { get; set; } = new();
    public int MealsCount { get; set; }
    public DateTimeOffset PickupFrom { get; set; }
    public DateTimeOffset PickupUntil { get; set; }
    public PriceBreakdownResponse Breakdown { get; set; } = new();
}
