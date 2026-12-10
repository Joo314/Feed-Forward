using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Admin;

public class FlaggedProviderResponse
{
    public int ProviderId { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public ApprovalStatus ApprovalStatus { get; set; }
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
}
