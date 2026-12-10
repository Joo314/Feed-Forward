using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class ReportRepository : GenericRepository<Report>, IReportRepository
{
    public ReportRepository(AppDbContext dbContext) : base(dbContext) { }

    public async Task<bool> ExistsForOrderAsync(int orderId) => await _dbSet.AnyAsync(r => r.OrderId == orderId);

    public async Task<Report?> GetWithOrderAsync(int reportId) =>
        await _dbSet.Include(r => r.Donor).FirstOrDefaultAsync(r => r.Id == reportId);

    public async Task<PageData<Report>> GetPageAsync(ReportStatus? status, int page, int pageSize)
    {
        var query = _dbSet.AsNoTracking().Include(r => r.Donor).AsQueryable();
        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);
        return await query.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).ToPageAsync(page, pageSize);
    }
}
