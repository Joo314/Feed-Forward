namespace FeedForward.DAL.External.Push;

// Push notifications to a user's devices (FR-20.1, FR-20.3).
public interface IPushSender
{
    bool IsConfigured { get; }

    // Returns the tokens the push service says are no longer registered (to delete them).
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, string title, string body,
        IReadOnlyDictionary<string, string> data, CancellationToken cancellationToken = default);
}
