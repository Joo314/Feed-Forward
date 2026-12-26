namespace FeedForward.DAL.External.Ai;

public record AiAllocation(int RestaurantId, IReadOnlyList<AiItem> Items, DateTimeOffset PickupFrom, DateTimeOffset PickupUntil);
