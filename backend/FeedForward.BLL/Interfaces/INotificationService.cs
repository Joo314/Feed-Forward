using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Notifications;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Interfaces;

public interface INotificationService
{
    // Stages an in-app notification; it is saved with the caller's SaveChangesAsync (same transaction as the order change).
    void Add(int userId, NotificationType type, int? orderId);

    Task AddForAdminsAsync(NotificationType type, int? orderId);

    Task<PagedResult<NotificationResponse>> ListMineAsync(int userId, PageRequest request);
}
