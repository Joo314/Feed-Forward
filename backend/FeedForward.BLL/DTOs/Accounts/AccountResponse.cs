using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Accounts;

// One account in the administrator list (FR-02).
public class AccountResponse
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public bool IsEmailVerified { get; set; }
    public ApprovalStatus? ApprovalStatus { get; set; }
    public string? ReviewNote { get; set; }
    public string? RestaurantName { get; set; }
    public VehicleType? VehicleType { get; set; }
    public int? ProviderId { get; set; }
    public bool? IsFlagged { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
