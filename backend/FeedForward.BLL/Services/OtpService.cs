using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Email;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-01.2 / FR-01.4: 6-digit email codes, stored hashed, valid 10 minutes, max 5 wrong attempts,
// resend at most once per 60 s; a new code invalidates the older unused ones of the same purpose.
public class OtpService : IOtpService
{
    private readonly IEmailOtpRepository _otpRepository;
    private readonly IEmailSender _emailSender;
    private readonly AuthSettings _settings;

    public OtpService(IEmailOtpRepository otpRepository, IEmailSender emailSender, AuthSettings settings)
    {
        _otpRepository = otpRepository;
        _emailSender = emailSender;
        _settings = settings;
    }

    public async Task<ServiceResult> SendAsync(User user, OtpPurpose purpose)
    {
        var now = DateTimeOffset.UtcNow;

        var latest = await _otpRepository.GetLatestUnusedAsync(user.Id, purpose);
        if (latest != null)
        {
            var waited = (now - latest.CreatedAt).TotalSeconds;
            if (waited < _settings.OtpResendSeconds)
                return ServiceResult.TooManyRequests(ErrorCodes.OtpResendTooSoon, (int)Math.Ceiling(_settings.OtpResendSeconds - waited));
        }

        // A new code invalidates the older unused ones (they expire now).
        foreach (var old in await _otpRepository.GetUnusedAsync(user.Id, purpose))
        {
            if (old.ExpiresAt > now)
                old.ExpiresAt = now;
        }

        var code = SecretGenerator.NewOtpCode();
        _otpRepository.Add(new EmailOtp
        {
            UserId = user.Id,
            Purpose = purpose,
            CodeHash = SecretHasher.Hash(HashInput(user.Id, purpose, code)),
            ExpiresAt = now.AddMinutes(_settings.OtpMinutes),
            Attempts = 0,
            CreatedAt = now
        });
        await _otpRepository.SaveChangesAsync();

        var subject = purpose == OtpPurpose.ResetPassword ? "Feed Forward: كود تغيير كلمة المرور" : "Feed Forward: كود تأكيد الإيميل";
        await _emailSender.SendAsync(user.Email, user.Name, subject,
            $"كود Feed Forward: {code}\nصالح لمدة {_settings.OtpMinutes} دقائق. لو مش انت اللي طلبته تجاهل الرسالة دي.");
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> VerifyAsync(User user, OtpPurpose purpose, string code)
    {
        var now = DateTimeOffset.UtcNow;
        var otp = await _otpRepository.GetLatestUnusedAsync(user.Id, purpose);

        if (otp == null)
            return ServiceResult.Invalid(ErrorCodes.OtpInvalid);
        if (otp.Attempts >= _settings.OtpMaxAttempts)
            return ServiceResult.Invalid(ErrorCodes.OtpTooManyAttempts);
        if (otp.ExpiresAt <= now)
            return ServiceResult.Invalid(ErrorCodes.OtpExpired);

        if (!SecretHasher.Matches(HashInput(user.Id, purpose, code), otp.CodeHash))
        {
            otp.Attempts++;
            await _otpRepository.SaveChangesAsync();
            return ServiceResult.Invalid(otp.Attempts >= _settings.OtpMaxAttempts
                ? ErrorCodes.OtpTooManyAttempts
                : ErrorCodes.OtpInvalid);
        }

        otp.UsedAt = now;
        return ServiceResult.Success();
    }

    // The user id and purpose are part of the hash, so a code is only valid for its own user and purpose.
    private static string HashInput(int userId, OtpPurpose purpose, string code) => $"{userId}:{purpose}:{code}";
}
