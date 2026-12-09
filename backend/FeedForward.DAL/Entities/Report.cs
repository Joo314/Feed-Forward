using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Donor report of an undelivered order (one per order, within 24 h). Table: Reports.</summary>
public class Report
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int DonorId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public ReportStatus Status { get; set; }
    public int? ReviewedByAdminId { get; set; }
    public string? AdminNote { get; set; }
    public bool SuspendProvider { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }

    // Navigation properties
    public Order Order { get; set; } = null!;
    public User Donor { get; set; } = null!;
    public User? ReviewedByAdmin { get; set; }
}
