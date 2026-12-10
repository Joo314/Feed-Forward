using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Notifications;

public class NotificationResponse
{
    public int Id { get; set; }
    public int? OrderId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
