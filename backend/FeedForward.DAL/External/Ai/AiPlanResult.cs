namespace FeedForward.DAL.External.Ai;

// Allocations is empty when no meal fits (NO_PLAN).
public record AiPlanResult(string ModelVersion, string? Shortfall, decimal? BudgetNeeded, decimal? Total, IReadOnlyList<AiAllocation> Allocations);
