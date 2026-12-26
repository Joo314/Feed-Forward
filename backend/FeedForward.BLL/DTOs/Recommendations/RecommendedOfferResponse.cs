namespace FeedForward.BLL.DTOs.Recommendations;

public class RecommendedOfferResponse : OfferResponse
{
    // Sent back as recommendationEventId when the donor orders this offer (FR-10.1).
    public int RecommendationEventId { get; set; }
    public int Position { get; set; }
    // Fewer meals than asked: the most this budget buys here. BudgetForAllMeals = the total for all of them, when known.
    public bool IsPartial { get; set; }
    public decimal? BudgetForAllMeals { get; set; }
    public decimal RemainingBudget { get; set; }
}
