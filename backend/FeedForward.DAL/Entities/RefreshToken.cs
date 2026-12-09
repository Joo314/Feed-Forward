namespace FeedForward.DAL.Entities;

/// <summary>Rotated refresh tokens (7 days), stored hashed. Table: RefreshTokens.</summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
}
