using FeedForward.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class DeliveryRiskRepository : GenericRepository<DeliveryRiskAssessment>, IDeliveryRiskRepository
{
    public DeliveryRiskRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<List<DeliveryRiskAssessment>> GetRoundsAsync(IReadOnlyCollection<int> orderIds) =>
        await (from a in _dbSet.AsNoTracking()
               join o in _dbContext.Orders on a.OrderId equals o.Id
               where orderIds.Contains(a.OrderId) && a.AssessedAt >= o.StatusChangedAt
               select a).ToListAsync();
}
