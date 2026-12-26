namespace FeedForward.DAL.External.Ai;

public record AiOffer(int RestaurantId, IReadOnlyList<AiItem> Items, decimal Total, decimal Score, decimal? BudgetForAllMeals,
    DateTimeOffset PickupFrom, DateTimeOffset PickupUntil);
