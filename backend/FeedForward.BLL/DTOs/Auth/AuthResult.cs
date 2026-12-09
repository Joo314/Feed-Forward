using FeedForward.BLL.DTOs.Accounts;

namespace FeedForward.BLL.DTOs.Auth;

// Login / refresh result inside the server. The refresh token goes only into the httpOnly cookie, never in the body.
public class AuthResult
{
    public AccessToken AccessToken { get; set; } = null!;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAt { get; set; }
    public UserResponse User { get; set; } = null!;
}
