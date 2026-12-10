using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Accounts;

// The signed-in user (GET /users/me, login response).
public class UserResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsActive { get; set; }

    // Restaurant / DeliveryProvider only.
    public ApprovalStatus? ApprovalStatus { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
