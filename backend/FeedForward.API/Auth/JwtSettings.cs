namespace FeedForward.API.Auth;

// "Jwt" in appsettings.json; the signing Key only in User Secrets (Jwt:Key, at least 32 characters).
public class JwtSettings
{
    public string Issuer { get; set; } = "FeedForward.Api";
    public string Audience { get; set; } = "FeedForward.Web";
    public int AccessTokenMinutes { get; set; } = 15;
    public string Key { get; set; } = string.Empty;
}
