using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Accounts;

// PUT /admin/accounts/{userId}/status: Approved (approve or reactivate), Rejected, Suspended.
public class UpdateAccountStatusRequest
{
    public ApprovalStatus? Status { get; set; }
    public string? ReviewNote { get; set; }
}
