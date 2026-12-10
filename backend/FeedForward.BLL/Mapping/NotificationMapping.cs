using FeedForward.BLL.DTOs.Notifications;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Mapping;

public static class NotificationMapping
{
    public static NotificationResponse ToResponse(this Notification notification) => new()
    {
        Id = notification.Id,
        OrderId = notification.OrderId,
        Type = notification.Type,
        Title = notification.Title,
        Message = notification.Message,
        IsRead = notification.IsRead,
        CreatedAt = notification.CreatedAt
    };
}
