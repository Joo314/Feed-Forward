using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// FR-02.1, FR-02.2: administrator account review.
public class AccountReviewServiceTests : IClassFixture<TestDatabase>
{
    private readonly TestServices _services;

    public AccountReviewServiceTests(TestDatabase database) => _services = new TestServices(database);

    [Fact]
    public async Task List_FiltersPending_AndPages()
    {
        for (var i = 0; i < 3; i++)
            await _services.AuthService().RegisterAsync(TestData.Restaurant());

        var page = await _services.AccountReview().ListAsync(new ListAccountsRequest
        {
            Role = UserRole.Restaurant, Status = ApprovalStatus.Pending, Page = 1, PageSize = 2
        });

        Assert.Equal(2, page.Items.Count);
        Assert.True(page.TotalCount >= 3);
        Assert.All(page.Items, a => Assert.Equal(ApprovalStatus.Pending, a.ApprovalStatus));
    }

    [Fact]
    public async Task Approve_PendingRestaurant_Works()
    {
        var adminId = await NewAdminAsync();
        var userId = await _services.RegisterVerifiedAsync(TestData.Restaurant());

        var result = await _services.AccountReview().UpdateStatusAsync(adminId, userId,
            new UpdateAccountStatusRequest { Status = ApprovalStatus.Approved, ReviewNote = "تمام" });

        Assert.True(result.Succeeded);
        Assert.Equal(ApprovalStatus.Approved, result.Data!.ApprovalStatus);
        Assert.Equal("تمام", result.Data.ReviewNote);
    }

    [Fact]
    public async Task Rejected_AccountCannotLogIn()
    {
        var adminId = await NewAdminAsync();
        var request = TestData.Provider();
        var userId = await _services.RegisterVerifiedAsync(request);

        await _services.AccountReview().UpdateStatusAsync(adminId, userId, new UpdateAccountStatusRequest { Status = ApprovalStatus.Rejected });

        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });
        Assert.Equal(ErrorCodes.AccountInactive, login.ErrorCode);
    }

    [Fact]
    public async Task Suspended_AccountCannotLogIn_AndLosesItsTokens()
    {
        var adminId = await NewAdminAsync();
        var request = TestData.Restaurant();
        var userId = await _services.RegisterVerifiedAsync(request);
        await _services.AccountReview().UpdateStatusAsync(adminId, userId, new UpdateAccountStatusRequest { Status = ApprovalStatus.Approved });
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        var suspended = await _services.AccountReview().UpdateStatusAsync(adminId, userId, new UpdateAccountStatusRequest { Status = ApprovalStatus.Suspended });

        Assert.True(suspended.Succeeded);
        Assert.False((await _services.AuthService().RefreshAsync(login.Data!.RefreshToken)).Succeeded);
        Assert.Equal(ErrorCodes.AccountInactive,
            (await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password })).ErrorCode);

        // Reactivate: Suspended → Approved.
        var reactivated = await _services.AccountReview().UpdateStatusAsync(adminId, userId, new UpdateAccountStatusRequest { Status = ApprovalStatus.Approved });
        Assert.True(reactivated.Succeeded);
        Assert.True((await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password })).Succeeded);
    }

    [Fact]
    public async Task InvalidTransition_IsConflict()
    {
        var adminId = await NewAdminAsync();
        var userId = await _services.RegisterVerifiedAsync(TestData.Restaurant());

        // A Pending account cannot be suspended.
        var result = await _services.AccountReview().UpdateStatusAsync(adminId, userId, new UpdateAccountStatusRequest { Status = ApprovalStatus.Suspended });

        Assert.Equal(ErrorCodes.InvalidState, result.ErrorCode);
    }

    [Fact]
    public async Task Donor_CanBeSuspendedAndReactivated_ButNotRejected()
    {
        var adminId = await NewAdminAsync();
        var userId = await _services.RegisterVerifiedAsync(TestData.Donor());

        Assert.Equal(ErrorCodes.InvalidState, (await _services.AccountReview().UpdateStatusAsync(adminId, userId,
            new UpdateAccountStatusRequest { Status = ApprovalStatus.Rejected })).ErrorCode);
        Assert.False((await _services.AccountReview().UpdateStatusAsync(adminId, userId,
            new UpdateAccountStatusRequest { Status = ApprovalStatus.Suspended })).Data!.IsActive);
        Assert.True((await _services.AccountReview().UpdateStatusAsync(adminId, userId,
            new UpdateAccountStatusRequest { Status = ApprovalStatus.Approved })).Data!.IsActive);
    }

    [Fact]
    public async Task Admin_CannotChangeOwnAccount()
    {
        var adminId = await NewAdminAsync();

        var result = await _services.AccountReview().UpdateStatusAsync(adminId, adminId, new UpdateAccountStatusRequest { Status = ApprovalStatus.Suspended });

        Assert.Equal(ErrorCodes.CannotChangeOwnAccount, result.ErrorCode);
    }

    [Fact]
    public async Task UnknownAccount_IsNotFound()
    {
        var adminId = await NewAdminAsync();

        var result = await _services.AccountReview().UpdateStatusAsync(adminId, 999_999, new UpdateAccountStatusRequest { Status = ApprovalStatus.Approved });

        Assert.Equal(ErrorCodes.NotFound, result.ErrorCode);
    }

    private async Task<int> NewAdminAsync()
    {
        var request = TestData.Donor();
        request.Role = UserRole.Admin;
        request.AdminCode = TestData.AdminCode;
        return await _services.RegisterVerifiedAsync(request);
    }
}
