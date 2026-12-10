using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>6-digit email codes for email verification and password reset. Table: EmailOtps.</summary>
public class EmailOtp
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public OtpPurpose Purpose { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
}
