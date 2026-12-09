namespace FeedForward.BLL.DTOs.Meals;

// POST /meals (multipart form; the image is a separate optional "image" field).
public class CreateMealRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public decimal? OriginalPrice { get; set; }
    public decimal? DiscountedPrice { get; set; }
    public int? Quantity { get; set; }
    public DateTimeOffset? PickupFrom { get; set; }
    public DateTimeOffset? PickupUntil { get; set; }
}
