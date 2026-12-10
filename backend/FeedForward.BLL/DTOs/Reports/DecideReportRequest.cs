using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Reports;

// PUT /admin/reports/{id} (FR-24): Confirmed → order Failed and refunded (optional provider suspension); Rejected → Delivered.
public class DecideReportRequest
{
    public ReportStatus? Status { get; set; }
    public string? AdminNote { get; set; }
    public bool SuspendProvider { get; set; }
}
