namespace FeedForward.DAL.External.Ai;

public record AiRecommendationResult(string ModelVersion, decimal? MinimumBudget, IReadOnlyList<AiOffer> Offers);
