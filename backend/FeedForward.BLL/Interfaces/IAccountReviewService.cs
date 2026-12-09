using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.Interfaces;

// FR-02: administrator reviews accounts (approve / reject / suspend / reactivate).
public interface IAccountReviewService
{
    Task<PagedResult<AccountResponse>> ListAsync(ListAccountsRequest request);
    Task<ServiceResult<AccountResponse>> UpdateStatusAsync(int adminId, int userId, UpdateAccountStatusRequest request);
}
