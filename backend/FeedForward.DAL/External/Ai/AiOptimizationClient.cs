using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Ai;

// POST /donations/optimize. FR-29.
public class AiOptimizationClient : AiClientBase, IAiOptimizationClient
{
    private const string Path = "donations/optimize";

    public AiOptimizationClient(HttpClient httpClient, AiSettings settings, ILogger<AiOptimizationClient> logger) : base(httpClient, settings, logger) { }

    public async Task<AiPlanResult?> OptimizeAsync(AiPlanRequest request, CancellationToken cancellationToken = default)
    {
        var answer = await SendAsync<Answer>(HttpMethod.Post, Path, JsonBody(request), cancellationToken);
        if (answer == null)
            return null;
        if (answer.RequestId != request.RequestId)
            return Rejected<AiPlanResult>(Path, "another request id");
        if (string.IsNullOrWhiteSpace(answer.ModelVersion) || answer.ModelVersion.Length > 20)
            return Rejected<AiPlanResult>(Path, "bad model version");
        if (answer.SolverStatus is not ("OPTIMAL" or "FEASIBLE" or "NO_PLAN"))
            return Rejected<AiPlanResult>(Path, "unknown solver status");
        if (answer.Shortfall is not (null or "BUDGET" or "NOT_ENOUGH_MEALS"))
            return Rejected<AiPlanResult>(Path, "unknown shortfall");
        if (answer.Allocations == null || (answer.SolverStatus == "NO_PLAN") != (answer.Allocations.Count == 0)
            || answer.Allocations.Any(a => a.Items == null || a.Items.Count == 0))
            return Rejected<AiPlanResult>(Path, "status and allocations do not agree");

        return new AiPlanResult(answer.ModelVersion, answer.Shortfall, answer.BudgetNeeded, answer.Total, answer.Allocations);
    }

    private sealed record Answer(string? RequestId, string? ModelVersion, string? SolverStatus, string? Shortfall, decimal? BudgetNeeded,
        decimal? Total, List<AiAllocation>? Allocations);
}
