namespace FeedForward.BLL.DTOs.Recommendations;

public class OfferItemResponse
{
    public int MealId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}
