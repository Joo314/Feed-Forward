using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;

namespace FeedForward.Tests.Infrastructure;

// Test double of the AI service. By default it does not answer (null), like a service that is down.
public class FakeAi : IAiProofClient, IAiRecommendationClient, IAiOptimizationClient, IAiModelClient
{
    public Queue<AiProofResult> Proofs { get; } = new();
    public Func<AiRecommendationRequest, AiRecommendationResult?>? Recommend { get; set; }
    public Func<AiPlanRequest, AiPlanResult?>? Optimize { get; set; }
    public List<IReadOnlyCollection<string>> PriorHashes { get; } = new();
    public int RecommendCalls { get; private set; }

    public Task<AiProofResult?> VerifyAsync(byte[] photo, IReadOnlyCollection<string> priorHashes, CancellationToken cancellationToken = default)
    {
        PriorHashes.Add(priorHashes);
        return Task.FromResult(Proofs.TryDequeue(out var result) ? result : null);
    }

    public Task<AiRecommendationResult?> RecommendAsync(AiRecommendationRequest request, CancellationToken cancellationToken = default)
    {
        RecommendCalls++;
        return Task.FromResult(Recommend?.Invoke(request));
    }

    public Task<AiPlanResult?> OptimizeAsync(AiPlanRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(Optimize?.Invoke(request));

    public Task<IReadOnlyList<AiModelInfo>?> GetModelsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AiModelInfo>?>(new[] { new AiModelInfo("ProofCheck", "proof-test", "test://proof", "2026", null) });

    public static AiProofResult Proof(ProofCheckStatus status, string hash, params string[] reasons) =>
        new(status, reasons, 0.1m, 0.9m, 0.8m, 1, hash, "proof-test");
}
