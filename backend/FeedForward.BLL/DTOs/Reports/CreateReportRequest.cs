namespace FeedForward.BLL.DTOs.Reports;

// POST /orders/{id}/report (FR-23).
public class CreateReportRequest
{
    public string? Reason { get; set; }
}
