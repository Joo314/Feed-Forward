using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Reports;

public class ReportResponse
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string DonorName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public ReportStatus Status { get; set; }
    public string? AdminNote { get; set; }
    public bool SuspendProvider { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}
