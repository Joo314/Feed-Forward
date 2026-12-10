using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// FR-01.1, FR-01.3, FR-01.4, FR-01.5.
public class AuthServiceTests : IClassFixture<TestDatabase>
{
    private readonly TestServices _services;

    public AuthServiceTests(TestDatabase database) => _services = new TestServices(database);

    [Fact]
    public async Task Register_DuplicateEmail_IsRejected()
    {
        var email = TestData.NewEmail();
        await _services.AuthService().RegisterAsync(TestData.Donor(email: email));

        var second = await _services.AuthService().RegisterAsync(TestData.Donor(email: email.ToUpperInvariant()));

        Assert.False(second.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, second.ErrorType);
        Assert.Equal(ErrorCodes.EmailTaken, second.ErrorCode);
    }

    [Fact]
    public async Task Register_DuplicatePhone_IsRejected()
    {
        var phone = TestData.NewPhone();
        await _services.AuthService().RegisterAsync(TestData.Donor(phone: phone));

        var second = await _services.AuthService().RegisterAsync(TestData.Donor(phone: phone));

        Assert.Equal(ErrorCodes.PhoneTaken, second.ErrorCode);
    }

    [Fact]
    public async Task Register_AdminWithoutValidCode_IsRejected()
    {
        var request = TestData.Donor();
        request.Role = UserRole.Admin;
        request.AdminCode = "WRONG";

        var result = await _services.AuthService().RegisterAsync(request);

        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
        Assert.Equal(ErrorCodes.AdminCodeInvalid, result.ErrorCode);
    }

    [Fact]
    public async Task Register_AdminWithValidCode_CreatesAdminWithoutProfile()
    {
        var request = TestData.Donor();
        request.Role = UserRole.Admin;
        request.AdminCode = TestData.AdminCode;

        var result = await _services.AuthService().RegisterAsync(request);

        Assert.True(result.Succeeded);
        await using var context = _services.NewContext();
        Assert.False(await context.Restaurants.AnyAsync(r => r.UserId == result.Data!.UserId));
        Assert.False(await context.DeliveryProviders.AnyAsync(p => p.UserId == result.Data!.UserId));
    }

    [Fact]
    public async Task Register_Restaurant_CreatesPendingProfile_AndSendsOtp()
    {
        var request = TestData.Restaurant();

        var result = await _services.AuthService().RegisterAsync(request);

        Assert.True(result.Succeeded);
        Assert.False(result.Data!.IsEmailVerified);
        Assert.Equal(1, _services.Email.CountFor(request.Email));
        await using var context = _services.NewContext();
        var restaurant = await context.Restaurants.SingleAsync(r => r.UserId == result.Data.UserId);
        Assert.Equal(ApprovalStatus.Pending, restaurant.ApprovalStatus);
        Assert.Equal("مطعم الاختبار", restaurant.Name);
        var user = await context.Users.SingleAsync(u => u.Id == result.Data.UserId);
        Assert.NotEqual(TestData.Password, user.PasswordHash);
    }

    [Fact]
    public async Task Register_Provider_CreatesPendingProfile()
    {
        var result = await _services.AuthService().RegisterAsync(TestData.Provider());

        await using var context = _services.NewContext();
        var provider = await context.DeliveryProviders.SingleAsync(p => p.UserId == result.Data!.UserId);
        Assert.Equal(ApprovalStatus.Pending, provider.ApprovalStatus);
        Assert.Equal(VehicleType.Motorcycle, provider.VehicleType);
        Assert.True(provider.LocationConsent);
    }

    [Fact]
    public async Task Login_UnverifiedPhone_IsRefused()
    {
        var request = TestData.Donor();
        await _services.AuthService().RegisterAsync(request);

        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        Assert.Equal(ServiceErrorType.Forbidden, login.ErrorType);
        Assert.Equal(ErrorCodes.EmailNotVerified, login.ErrorCode);
    }

    [Fact]
    public async Task Login_WrongPassword_IsRefused()
    {
        var request = TestData.Donor();
        await _services.RegisterVerifiedAsync(request);

        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = "wrong1234" });

        Assert.Equal(ServiceErrorType.Unauthorized, login.ErrorType);
        Assert.Equal(ErrorCodes.InvalidCredentials, login.ErrorCode);
    }

    [Fact]
    public async Task Login_UnknownAccount_GivesSameAnswerAsWrongPassword()
    {
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = TestData.NewEmail(), Password = TestData.Password });

        Assert.Equal(ErrorCodes.InvalidCredentials, login.ErrorCode);
    }

    [Fact]
    public async Task Login_PendingRestaurant_CanLogIn_ByEmailOrPhone()
    {
        var request = TestData.Restaurant();
        await _services.RegisterVerifiedAsync(request);

        var byEmail = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email.ToUpperInvariant(), Password = TestData.Password });
        var byPhone = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Phone, Password = TestData.Password });

        Assert.True(byEmail.Succeeded);
        Assert.True(byPhone.Succeeded);
        Assert.Equal(ApprovalStatus.Pending, byEmail.Data!.User.ApprovalStatus);
        Assert.Equal(UserRole.Restaurant, byEmail.Data.User.Role);
        Assert.False(string.IsNullOrEmpty(byEmail.Data.AccessToken.Token));
        Assert.False(string.IsNullOrEmpty(byEmail.Data.RefreshToken));
    }

    [Fact]
    public async Task RefreshToken_IsStoredHashed()
    {
        var request = TestData.Donor();
        await _services.RegisterVerifiedAsync(request);

        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        await using var context = _services.NewContext();
        Assert.False(await context.RefreshTokens.AnyAsync(t => t.TokenHash == login.Data!.RefreshToken));
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReuseRevokesAllTokens()
    {
        var request = TestData.Donor();
        var userId = await _services.RegisterVerifiedAsync(request);
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });
        var first = login.Data!.RefreshToken;

        var refreshed = await _services.AuthService().RefreshAsync(first);
        Assert.True(refreshed.Succeeded);
        Assert.NotEqual(first, refreshed.Data!.RefreshToken);

        // Reusing the rotated (revoked) token is treated as theft: every token of the user is revoked.
        var reuse = await _services.AuthService().RefreshAsync(first);
        Assert.Equal(ErrorCodes.RefreshTokenInvalid, reuse.ErrorCode);

        var newerAfterReuse = await _services.AuthService().RefreshAsync(refreshed.Data.RefreshToken);
        Assert.False(newerAfterReuse.Succeeded);
        await using var context = _services.NewContext();
        Assert.False(await context.RefreshTokens.AnyAsync(t => t.UserId == userId && t.RevokedAt == null));
    }

    [Fact]
    public async Task Refresh_ExpiredToken_IsRejected()
    {
        var request = TestData.Donor();
        var userId = await _services.RegisterVerifiedAsync(request);
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        await using (var context = _services.NewContext())
        {
            var token = await context.RefreshTokens.SingleAsync(t => t.UserId == userId);
            token.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await context.SaveChangesAsync();
        }

        var result = await _services.AuthService().RefreshAsync(login.Data!.RefreshToken);
        Assert.Equal(ErrorCodes.RefreshTokenInvalid, result.ErrorCode);
    }

    [Fact]
    public async Task Logout_RevokesTheToken()
    {
        var request = TestData.Donor();
        await _services.RegisterVerifiedAsync(request);
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        await _services.AuthService().LogoutAsync(login.Data!.RefreshToken);

        var refresh = await _services.AuthService().RefreshAsync(login.Data.RefreshToken);
        Assert.False(refresh.Succeeded);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_IsRejected()
    {
        var request = TestData.Donor();
        var userId = await _services.RegisterVerifiedAsync(request);

        var result = await _services.AuthService().ChangePasswordAsync(userId,
            new ChangePasswordRequest { CurrentPassword = "wrong1234", NewPassword = "newpass123" });

        Assert.Equal(ErrorCodes.CurrentPasswordWrong, result.ErrorCode);
    }

    [Fact]
    public async Task ChangePassword_RevokesAllRefreshTokens_AndNewPasswordWorks()
    {
        var request = TestData.Donor();
        var userId = await _services.RegisterVerifiedAsync(request);
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        var result = await _services.AuthService().ChangePasswordAsync(userId,
            new ChangePasswordRequest { CurrentPassword = TestData.Password, NewPassword = "newpass123" });

        Assert.True(result.Succeeded);
        Assert.False((await _services.AuthService().RefreshAsync(login.Data!.RefreshToken)).Succeeded);
        Assert.False((await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password })).Succeeded);
        Assert.True((await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = "newpass123" })).Succeeded);
    }

    [Fact]
    public async Task ForgotAndResetPassword_ByEmail_RevokesTokens()
    {
        var request = TestData.Donor();
        await _services.RegisterVerifiedAsync(request);
        var login = await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Email, Password = TestData.Password });

        Assert.True((await _services.AuthService().ForgotPasswordAsync(new ForgotPasswordRequest { Email = request.Email })).Succeeded);
        var reset = await _services.AuthService().ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = request.Email,
            Code = _services.Email.LastCodeFor(request.Email),
            NewPassword = "reset1234"
        });

        Assert.True(reset.Succeeded);
        Assert.False((await _services.AuthService().RefreshAsync(login.Data!.RefreshToken)).Succeeded);
        Assert.True((await _services.AuthService().LoginAsync(new LoginRequest { Login = request.Phone, Password = "reset1234" })).Succeeded);
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_GivesSameAnswer()
    {
        var result = await _services.AuthService().ForgotPasswordAsync(new ForgotPasswordRequest { Email = TestData.NewEmail() });

        Assert.True(result.Succeeded);
    }
}
