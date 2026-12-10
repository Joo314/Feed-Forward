namespace FeedForward.BLL.DTOs.Admin;

// PUT /admin/providers/{id}/flag (FR-22.3).
public class UpdateProviderFlagRequest
{
    public bool? IsFlagged { get; set; }
    public string? Reason { get; set; }
}
