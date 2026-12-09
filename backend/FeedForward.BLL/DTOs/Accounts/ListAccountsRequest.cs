using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Accounts;

// GET /admin/accounts?role=&status=&search=&page=&pageSize=
public class ListAccountsRequest : PageRequest
{
    public UserRole? Role { get; set; }
    public ApprovalStatus? Status { get; set; }
    public string? Search { get; set; }
}
