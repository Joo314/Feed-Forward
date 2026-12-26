using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Ai;

// GET /models. FR-31.
public class AiModelClient : AiClientBase, IAiModelClient
{
    public AiModelClient(HttpClient httpClient, AiSettings settings, ILogger<AiModelClient> logger) : base(httpClient, settings, logger) { }

    public async Task<IReadOnlyList<AiModelInfo>?> GetModelsAsync(CancellationToken cancellationToken = default) =>
        (await SendAsync<Answer>(HttpMethod.Get, "models", null, cancellationToken))?.Models;

    private sealed record Answer(List<AiModelInfo>? Models);
}
