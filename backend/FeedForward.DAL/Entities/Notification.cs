using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Entities;

/// <summary>In-app notifications (e-mail and push for key events). Table: Notifications.</summary>
public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? OrderId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Navigation properties
    public User User { get; set; } = null!;
    public Order? Order { get; set; }
}
