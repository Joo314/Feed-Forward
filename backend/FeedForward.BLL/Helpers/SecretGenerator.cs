using System.Security.Cryptography;

namespace FeedForward.BLL.Helpers;

public static class SecretGenerator
{
    // 6-digit OTP (FR-01.2), from a cryptographic random source.
    public static string NewOtpCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    // Refresh token: 32 random bytes as 64 hex characters.
    public static string NewRefreshToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
