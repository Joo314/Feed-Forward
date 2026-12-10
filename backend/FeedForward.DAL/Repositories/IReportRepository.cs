using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IReportRepository : IGenericRepository<Report>
{
    Task<bool> ExistsForOrderAsync(int orderId);
    Task<Report?> GetWithOrderAsync(int reportId);
    Task<PageData<Report>> GetPageAsync(ReportStatus? status, int page, int pageSize);
}
