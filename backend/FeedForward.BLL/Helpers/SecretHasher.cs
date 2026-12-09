using System.Security.Cryptography;
using System.Text;

namespace FeedForward.BLL.Helpers;

// SHA-256 for values stored hashed (refresh tokens, OTP codes; AGENTS: Security).
public static class SecretHasher
{
    public static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static bool Matches(string value, string hash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Hash(value)), Encoding.UTF8.GetBytes(hash));
}
