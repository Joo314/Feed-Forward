namespace FeedForward.DAL.External.Ai;

public interface IAiOptimizationClient
{
    // Null = no usable answer in time (the donor gets single-restaurant recommendations, BR-19).
    Task<AiPlanResult?> OptimizeAsync(AiPlanRequest request, CancellationToken cancellationToken = default);
}
