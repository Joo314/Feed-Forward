namespace FeedForward.BLL.DTOs.Auth;

// FR-01.3: login with email or phone + password.
public class LoginRequest
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
