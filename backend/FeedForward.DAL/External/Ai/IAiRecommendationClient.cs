namespace FeedForward.DAL.External.Ai;

public interface IAiRecommendationClient
{
    // Null = no usable answer in time (the API ranks the offers by total price, BR-19).
    Task<AiRecommendationResult?> RecommendAsync(AiRecommendationRequest request, CancellationToken cancellationToken = default);
}
