using FeedForward.BLL.DTOs.Accounts;

namespace FeedForward.BLL.DTOs.Auth;

// Body of login / refresh: the access token (kept in memory by the frontend) and the signed-in user.
public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public UserResponse User { get; set; } = null!;
}
