using FeedForward.BLL.DTOs.Meals;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Mapping;

// The meal must be loaded with its Restaurant.
public static class MealMapping
{
    public static MealResponse ToResponse(this Meal meal) => new()
    {
        Id = meal.Id,
        RestaurantId = meal.RestaurantId,
        RestaurantName = meal.Restaurant?.Name ?? string.Empty,
        RestaurantAddress = meal.Restaurant?.Address ?? string.Empty,
        Name = meal.Name,
        Description = meal.Description,
        ImageUrl = meal.ImageUrl,
        OriginalPrice = meal.OriginalPrice,
        DiscountedPrice = meal.DiscountedPrice,
        QuantityListed = meal.QuantityListed,
        QuantityAvailable = meal.QuantityAvailable,
        PickupFrom = meal.PickupFrom,
        PickupUntil = meal.PickupUntil,
        Status = meal.Status,
        CreatedAt = meal.CreatedAt
    };
}
