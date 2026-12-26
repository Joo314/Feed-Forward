namespace FeedForward.BLL.DTOs.Recommendations;

public class RecommendationsResponse
{
    public int RequestId { get; set; }
    // The AI did not answer: offers sorted by total price (BR-19).
    public bool IsFallback { get; set; }
    // No offers: the smallest total that buys one meal, or null when there are no meals at all.
    public decimal? MinimumBudget { get; set; }
    public List<RecommendedOfferResponse> Offers { get; set; } = new();
}
