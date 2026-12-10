using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Errors;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// FR-01.2: phone verification by a 6-digit SMS code.
public class OtpTests : IClassFixture<TestDatabase>
{
    private readonly TestServices _services;

    public OtpTests(TestDatabase database) => _services = new TestServices(database);

    [Fact]
    public async Task Verify_CorrectCode_SetsEmailVerified()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);

        var verified = await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = _services.Email.LastCodeFor(request.Email) });

        Assert.True(verified.Succeeded);
        await using var context = _services.NewContext();
        Assert.True((await context.Users.SingleAsync(u => u.Id == registered.Data!.UserId)).IsEmailVerified);
        Assert.True(await context.EmailOtps.AnyAsync(o => o.UserId == registered.Data!.UserId && o.UsedAt != null));
    }

    [Fact]
    public async Task Otp_IsStoredHashed()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);

        await using var context = _services.NewContext();
        var otp = await context.EmailOtps.SingleAsync(o => o.UserId == registered.Data!.UserId);
        Assert.NotEqual(_services.Email.LastCodeFor(request.Email), otp.CodeHash);
    }

    [Fact]
    public async Task Resend_Within60Seconds_IsRejected()
    {
        var request = TestData.Donor();
        await _services.AuthService().RegisterAsync(request);

        var resend = await _services.AuthService().ResendOtpAsync(new ResendOtpRequest { Email = request.Email });

        Assert.Equal(ServiceErrorType.TooManyRequests, resend.ErrorType);
        Assert.Equal(ErrorCodes.OtpResendTooSoon, resend.ErrorCode);
        Assert.NotNull(resend.RetryAfterSeconds);
        Assert.Equal(1, _services.Email.CountFor(request.Email));
    }

    [Fact]
    public async Task NewOtp_InvalidatesTheOldOne()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);
        var oldCode = _services.Email.LastCodeFor(request.Email);
        await MoveOtpsBackAsync(registered.Data!.UserId, TimeSpan.FromSeconds(61));

        Assert.True((await _services.AuthService().ResendOtpAsync(new ResendOtpRequest { Email = request.Email })).Succeeded);
        var newCode = _services.Email.LastCodeFor(request.Email);

        if (oldCode != newCode)
        {
            var withOld = await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = oldCode });
            Assert.False(withOld.Succeeded);
        }

        await using var context = _services.NewContext();
        var otps = await context.EmailOtps.Where(o => o.UserId == registered.Data.UserId).OrderBy(o => o.Id).ToListAsync();
        Assert.Equal(2, otps.Count);
        Assert.True(otps[0].ExpiresAt <= DateTimeOffset.UtcNow);

        Assert.True((await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = newCode })).Succeeded);
    }

    [Fact]
    public async Task WrongCodeFiveTimes_MakesTheCodeInvalid()
    {
        var request = TestData.Donor();
        await _services.AuthService().RegisterAsync(request);
        var correct = _services.Email.LastCodeFor(request.Email);
        var wrong = correct == "000000" ? "111111" : "000000";

        ServiceResult last = ServiceResult.Success();
        for (var i = 0; i < 5; i++)
            last = await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = wrong });

        Assert.Equal(ErrorCodes.OtpTooManyAttempts, last.ErrorCode);
        var withCorrect = await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = correct });
        Assert.Equal(ErrorCodes.OtpTooManyAttempts, withCorrect.ErrorCode);
    }

    [Fact]
    public async Task ExpiredCode_IsRejected()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);
        await MoveOtpsBackAsync(registered.Data!.UserId, TimeSpan.FromMinutes(11));

        var result = await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = _services.Email.LastCodeFor(request.Email) });

        Assert.Equal(ErrorCodes.OtpExpired, result.ErrorCode);
    }

    [Fact]
    public async Task Verify_AlreadyVerifiedEmail_IsConflict()
    {
        var request = TestData.Donor();
        await _services.RegisterVerifiedAsync(request);

        var again = await _services.AuthService().VerifyEmailAsync(new VerifyEmailRequest { Email = request.Email, Code = "123456" });

        Assert.Equal(ErrorCodes.EmailAlreadyVerified, again.ErrorCode);
    }

    // Moves the user's codes back in time (sent earlier, expiring earlier).
    private async Task MoveOtpsBackAsync(int userId, TimeSpan by)
    {
        await using var context = _services.NewContext();
        foreach (var otp in await context.EmailOtps.Where(o => o.UserId == userId).ToListAsync())
        {
            otp.CreatedAt -= by;
            otp.ExpiresAt -= by;
        }
        await context.SaveChangesAsync();
    }
}
