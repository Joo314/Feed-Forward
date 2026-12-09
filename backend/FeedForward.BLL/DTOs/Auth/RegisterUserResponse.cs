using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Auth;

public class RegisterUserResponse
{
    public int UserId { get; set; }
    public UserRole Role { get; set; }
    public string Phone { get; set; } = string.Empty;
    public bool IsPhoneVerified { get; set; }
}
