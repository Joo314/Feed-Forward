namespace FeedForward.DAL.Entities;

/// <summary>Push notification tokens of a user's devices. Table: DeviceTokens.</summary>
public class DeviceToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
}
