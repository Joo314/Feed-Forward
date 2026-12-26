namespace FeedForward.BLL.DTOs.Recommendations;

// FR-29: one donation split across restaurants, priced with one gateway fee (BR-02b). Orders is empty when there is no plan;
// Recommendations then holds single-restaurant offers instead (BR-15, BR-19).
public class DonationPlanResponse
{
    public int RequestedMeals { get; set; }
    public int MealsCount { get; set; }
    public bool IsPartial { get; set; }
    // Why there are fewer meals: BUDGET or NOT_ENOUGH_MEALS. BudgetNeeded = the lowest total for all the meals, when known.
    public string? Shortfall { get; set; }
    public decimal? BudgetNeeded { get; set; }
    public List<OfferResponse> Orders { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal GatewayFee { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal RemainingBudget { get; set; }
    public RecommendationsResponse? Recommendations { get; set; }
}
