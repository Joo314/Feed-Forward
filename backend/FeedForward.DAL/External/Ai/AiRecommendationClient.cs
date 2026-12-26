using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Ai;

// POST /recommendations. FR-09.
public class AiRecommendationClient : AiClientBase, IAiRecommendationClient
{
    private const string Path = "recommendations";

    public AiRecommendationClient(HttpClient httpClient, AiSettings settings, ILogger<AiRecommendationClient> logger) : base(httpClient, settings, logger) { }

    public async Task<AiRecommendationResult?> RecommendAsync(AiRecommendationRequest request, CancellationToken cancellationToken = default)
    {
        var answer = await SendAsync<Answer>(HttpMethod.Post, Path, JsonBody(request), cancellationToken);
        if (answer == null)
            return null;
        if (answer.RequestId != request.RequestId)
            return Rejected<AiRecommendationResult>(Path, "another request id");
        if (string.IsNullOrWhiteSpace(answer.ModelVersion) || answer.ModelVersion.Length > 20)
            return Rejected<AiRecommendationResult>(Path, "bad model version");
        if (answer.Offers == null || answer.Offers.Any(o => o.Items == null || o.Items.Count == 0))
            return Rejected<AiRecommendationResult>(Path, "an offer without meals");

        return new AiRecommendationResult(answer.ModelVersion, answer.MinimumBudget, answer.Offers);
    }

    private sealed record Answer(string? RequestId, string? ModelVersion, decimal? MinimumBudget, List<AiOffer>? Offers);
}
