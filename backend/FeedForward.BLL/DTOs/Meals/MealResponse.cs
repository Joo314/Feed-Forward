using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Meals;

public class MealResponse
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public string RestaurantAddress { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal OriginalPrice { get; set; }
    public decimal DiscountedPrice { get; set; }
    public int QuantityListed { get; set; }
    public int QuantityAvailable { get; set; }
    public DateTimeOffset PickupFrom { get; set; }
    public DateTimeOffset PickupUntil { get; set; }
    public MealStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // FR-05: SHORT_PICKUP_WINDOW when the meal ends in less than 45 minutes (saved, but not recommendable).
    public List<string> Warnings { get; set; } = new();
}
