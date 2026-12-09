using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Discounted surplus meals listed by a restaurant. Table: Meals.</summary>
public class Meal
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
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
    public byte[] RowVersion { get; set; } = null!;

    // Navigation properties
    public Restaurant Restaurant { get; set; } = null!;
}
