using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Auth;

public class RegisterUserResponse
{
    public int UserId { get; set; }
    public UserRole Role { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool IsEmailVerified { get; set; }
}
