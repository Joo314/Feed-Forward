using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>Every account; one role per account. Table: Users.</summary>
public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public Restaurant? Restaurant { get; set; }
    public DeliveryProvider? DeliveryProvider { get; set; }
}
