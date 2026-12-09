namespace FeedForward.BLL.Interfaces;

// S2: base data, safe to run on every start (adds only what is missing).
public interface ISeedService
{
    Task SeedAsync();
}
