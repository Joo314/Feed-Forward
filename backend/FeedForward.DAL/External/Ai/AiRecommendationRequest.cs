namespace FeedForward.DAL.External.Ai;

// Body of POST /recommendations, exactly as ai_service/contract (an extra field is refused with 422).
public record AiRecommendationRequest(
    string RequestId,
    DateTimeOffset RequestedAt,
    decimal Budget,
    int MealsCount,
    decimal? AreaLatitude,
    decimal? AreaLongitude,
    IReadOnlyList<AiRecommendationRestaurant> Restaurants,
    IReadOnlyList<AiMeal> Meals,
    AiFees Fees,
    AiRecommendationSettings Settings);
