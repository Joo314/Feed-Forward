using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Devices;
using FeedForward.BLL.DTOs.Notifications;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Interfaces;

public interface INotificationService
{
    // Stages an in-app notification; it is saved with the caller's SaveChangesAsync (same transaction as the order change),
    // then sent by email / push in the background.
    void Add(int userId, NotificationType type, int? orderId);

    Task AddForAdminsAsync(NotificationType type, int? orderId);

    Task<PagedResult<NotificationResponse>> ListMineAsync(int userId, PageRequest request);

    // FR-20.2
    Task<ServiceResult> MarkReadAsync(int userId, int notificationId);
    Task MarkAllReadAsync(int userId);

    // FR-20.3: a token moves to the user who registers it last (one device, one signed-in user).
    Task RegisterDeviceAsync(int userId, RegisterDeviceRequest request);
    Task<ServiceResult> RemoveDeviceAsync(int userId, string token);
}
