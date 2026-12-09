namespace FeedForward.DAL.Repositories;

// One page read from the database. Page is 1-based and already clamped to the valid range.
public class PageData<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
}
