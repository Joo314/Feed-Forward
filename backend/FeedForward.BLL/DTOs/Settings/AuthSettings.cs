namespace FeedForward.BLL.DTOs.Settings;

// Token and OTP limits ("Auth" in appsettings.json). Values from SRS FR-01 and CLASSES_SPECS.
public class AuthSettings
{
    public int RefreshTokenDays { get; set; } = 7;
    public int OtpMinutes { get; set; } = 10;
    public int OtpMaxAttempts { get; set; } = 5;
    public int OtpResendSeconds { get; set; } = 60;
}
