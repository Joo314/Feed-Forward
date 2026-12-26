namespace FeedForward.DAL.External.Ai;

// Body of POST /donations/optimize, exactly as ai_service/contract.
public record AiPlanRequest(
    string RequestId,
    DateTimeOffset RequestedAt,
    decimal Budget,
    int MealsCount,
    int MaxRestaurants,
    int TimeLimitMs,
    IReadOnlyList<AiPlanRestaurant> Restaurants,
    IReadOnlyList<AiMeal> Meals,
    AiFees Fees,
    AiPlanSettings Settings);
