namespace FeedForward.DAL.External.Ai;

public interface IAiProofClient
{
    // Null = no usable answer in time (the photo then waits for the administrator, BR-19).
    Task<AiProofResult?> VerifyAsync(byte[] photo, IReadOnlyCollection<string> priorHashes, CancellationToken cancellationToken = default);
}
