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
    public async Task Verify_CorrectCode_SetsPhoneVerified()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);

        var verified = await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = _services.Sms.LastCodeFor(request.Phone) });

        Assert.True(verified.Succeeded);
        await using var context = _services.NewContext();
        Assert.True((await context.Users.SingleAsync(u => u.Id == registered.Data!.UserId)).IsPhoneVerified);
        Assert.True(await context.PhoneOtps.AnyAsync(o => o.UserId == registered.Data!.UserId && o.UsedAt != null));
    }

    [Fact]
    public async Task Otp_IsStoredHashed()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);

        await using var context = _services.NewContext();
        var otp = await context.PhoneOtps.SingleAsync(o => o.UserId == registered.Data!.UserId);
        Assert.NotEqual(_services.Sms.LastCodeFor(request.Phone), otp.CodeHash);
    }

    [Fact]
    public async Task Resend_Within60Seconds_IsRejected()
    {
        var request = TestData.Donor();
        await _services.AuthService().RegisterAsync(request);

        var resend = await _services.AuthService().ResendOtpAsync(new ResendOtpRequest { Phone = request.Phone });

        Assert.Equal(ServiceErrorType.TooManyRequests, resend.ErrorType);
        Assert.Equal(ErrorCodes.OtpResendTooSoon, resend.ErrorCode);
        Assert.NotNull(resend.RetryAfterSeconds);
        Assert.Equal(1, _services.Sms.CountFor(request.Phone));
    }

    [Fact]
    public async Task NewOtp_InvalidatesTheOldOne()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);
        var oldCode = _services.Sms.LastCodeFor(request.Phone);
        await MoveOtpsBackAsync(registered.Data!.UserId, TimeSpan.FromSeconds(61));

        Assert.True((await _services.AuthService().ResendOtpAsync(new ResendOtpRequest { Phone = request.Phone })).Succeeded);
        var newCode = _services.Sms.LastCodeFor(request.Phone);

        if (oldCode != newCode)
        {
            var withOld = await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = oldCode });
            Assert.False(withOld.Succeeded);
        }

        await using var context = _services.NewContext();
        var otps = await context.PhoneOtps.Where(o => o.UserId == registered.Data.UserId).OrderBy(o => o.Id).ToListAsync();
        Assert.Equal(2, otps.Count);
        Assert.True(otps[0].ExpiresAt <= DateTimeOffset.UtcNow);

        Assert.True((await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = newCode })).Succeeded);
    }

    [Fact]
    public async Task WrongCodeFiveTimes_MakesTheCodeInvalid()
    {
        var request = TestData.Donor();
        await _services.AuthService().RegisterAsync(request);
        var correct = _services.Sms.LastCodeFor(request.Phone);
        var wrong = correct == "000000" ? "111111" : "000000";

        ServiceResult last = ServiceResult.Success();
        for (var i = 0; i < 5; i++)
            last = await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = wrong });

        Assert.Equal(ErrorCodes.OtpTooManyAttempts, last.ErrorCode);
        var withCorrect = await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = correct });
        Assert.Equal(ErrorCodes.OtpTooManyAttempts, withCorrect.ErrorCode);
    }

    [Fact]
    public async Task ExpiredCode_IsRejected()
    {
        var request = TestData.Donor();
        var registered = await _services.AuthService().RegisterAsync(request);
        await MoveOtpsBackAsync(registered.Data!.UserId, TimeSpan.FromMinutes(11));

        var result = await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = _services.Sms.LastCodeFor(request.Phone) });

        Assert.Equal(ErrorCodes.OtpExpired, result.ErrorCode);
    }

    [Fact]
    public async Task Verify_AlreadyVerifiedPhone_IsConflict()
    {
        var request = TestData.Donor();
        await _services.RegisterVerifiedAsync(request);

        var again = await _services.AuthService().VerifyPhoneAsync(new VerifyPhoneRequest { Phone = request.Phone, Code = "123456" });

        Assert.Equal(ErrorCodes.PhoneAlreadyVerified, again.ErrorCode);
    }

    // Moves the user's codes back in time (sent earlier, expiring earlier).
    private async Task MoveOtpsBackAsync(int userId, TimeSpan by)
    {
        await using var context = _services.NewContext();
        foreach (var otp in await context.PhoneOtps.Where(o => o.UserId == userId).ToListAsync())
        {
            otp.CreatedAt -= by;
            otp.ExpiresAt -= by;
        }
        await context.SaveChangesAsync();
    }
}
