namespace FeedForward.DAL.Repositories;

public class HealthRepository : IHealthRepository
{
    private readonly AppDbContext _dbContext;

    public HealthRepository(AppDbContext dbContext) => _dbContext = dbContext;

    public async Task<bool> CanConnectAsync()
    {
        try
        {
            return await _dbContext.Database.CanConnectAsync();
        }
        catch
        {
            return false;
        }
    }
}
