using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Reports;

namespace FeedForward.BLL.Interfaces;

public interface IReportService
{
    Task<ServiceResult<ReportResponse>> CreateAsync(int donorId, int orderId, CreateReportRequest request);
    Task<PagedResult<ReportResponse>> ListAsync(ListReportsRequest request);
    Task<ServiceResult<ReportResponse>> DecideAsync(int adminId, int reportId, DecideReportRequest request);
}
