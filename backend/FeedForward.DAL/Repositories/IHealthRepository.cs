namespace FeedForward.DAL.Repositories;

public interface IHealthRepository
{
    Task<bool> CanConnectAsync();
}
