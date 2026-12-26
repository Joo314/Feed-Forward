namespace FeedForward.DAL.External.Ai;

public interface IAiModelClient
{
    // Null = no usable answer in time.
    Task<IReadOnlyList<AiModelInfo>?> GetModelsAsync(CancellationToken cancellationToken = default);
}
