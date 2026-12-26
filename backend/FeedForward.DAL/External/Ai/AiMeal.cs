namespace FeedForward.DAL.External.Ai;

// A candidate meal, in /recommendations and /donations/optimize.
public record AiMeal(int MealId, int RestaurantId, decimal Price, int Quantity, DateTimeOffset PickupFrom, DateTimeOffset PickupUntil);
