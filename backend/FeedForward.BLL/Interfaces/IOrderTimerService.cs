namespace FeedForward.BLL.Interfaces;

public interface IOrderTimerService
{
    // BR-07 / FR-19: one pass of every timer rule at the given time. Returns how many orders changed.
    Task<int> RunAsync(DateTimeOffset now);
}
