using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Reports;

public class ListReportsRequest : PageRequest
{
    public ReportStatus? Status { get; set; } = ReportStatus.Pending;
}
