using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-02.1 / FR-02.2 / FR-22.3: administrator decisions on accounts.
// Restaurants and providers: Pending → Approved / Rejected, Rejected → Approved, Approved → Suspended, Suspended → Approved (reactivate).
// Donors and admins have no approval: they are only suspended (IsActive = false) and reactivated.
// Rejected and Suspended accounts cannot log in (IsActive = false) and lose their refresh tokens.
public class AccountReviewService : IAccountReviewService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly INotificationService _notificationService;

    public AccountReviewService(IUserRepository userRepository, IRefreshTokenRepository refreshTokenRepository, INotificationService notificationService)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _notificationService = notificationService;
    }

    public async Task<PagedResult<AccountResponse>> ListAsync(ListAccountsRequest request)
    {
        var page = await _userRepository.GetAccountsPageAsync(request.Role, request.Status, request.Search, request.Page, request.PageSize);
        return PagedResult<AccountResponse>.From(page, request.PageSize, u => u.ToAccountResponse());
    }

    public async Task<ServiceResult<AccountResponse>> UpdateStatusAsync(int adminId, int userId, UpdateAccountStatusRequest request)
    {
        if (adminId == userId)
            return ServiceResult<AccountResponse>.Conflict(ErrorCodes.CannotChangeOwnAccount);

        var user = await _userRepository.GetWithProfilesAsync(userId);
        if (user == null)
            return ServiceResult<AccountResponse>.NotFound();

        var target = request.Status!.Value;
        var allowed = user.Restaurant != null || user.DeliveryProvider != null
            ? ApplyApproval(user, target, request.ReviewNote)
            : ApplyActivation(user, target);

        if (!allowed)
            return ServiceResult<AccountResponse>.Conflict(ErrorCodes.InvalidState);

        if (!user.IsActive)
        {
            foreach (var token in await _refreshTokenRepository.GetActiveByUserAsync(user.Id))
                token.RevokedAt = DateTimeOffset.UtcNow;
        }

        // FR-20.1: the restaurant / provider hears about the decision.
        if (user.Restaurant != null || user.DeliveryProvider != null)
        {
            if (target == ApprovalStatus.Approved)
                _notificationService.Add(user.Id, NotificationType.AccountApproved, null);
            else if (target == ApprovalStatus.Rejected)
                _notificationService.Add(user.Id, NotificationType.AccountRejected, null);
        }

        await _userRepository.SaveChangesAsync();
        return ServiceResult<AccountResponse>.Success(user.ToAccountResponse());
    }

    private static bool ApplyApproval(User user, ApprovalStatus target, string? note)
    {
        var current = user.Restaurant?.ApprovalStatus ?? user.DeliveryProvider!.ApprovalStatus;

        var allowed = target switch
        {
            ApprovalStatus.Approved => current is ApprovalStatus.Pending or ApprovalStatus.Rejected or ApprovalStatus.Suspended,
            ApprovalStatus.Rejected => current == ApprovalStatus.Pending,
            ApprovalStatus.Suspended => current == ApprovalStatus.Approved,
            _ => false
        };
        if (!allowed)
            return false;

        if (user.Restaurant != null)
        {
            user.Restaurant.ApprovalStatus = target;
            user.Restaurant.ReviewNote = note?.Trim();
        }
        else
        {
            user.DeliveryProvider!.ApprovalStatus = target;
            user.DeliveryProvider.ReviewNote = note?.Trim();
        }

        user.IsActive = target == ApprovalStatus.Approved;
        return true;
    }

    private static bool ApplyActivation(User user, ApprovalStatus target)
    {
        switch (target)
        {
            case ApprovalStatus.Suspended when user.IsActive:
                user.IsActive = false;
                return true;
            case ApprovalStatus.Approved when !user.IsActive:
                user.IsActive = true;
                return true;
            default:
                return false;
        }
    }
}
