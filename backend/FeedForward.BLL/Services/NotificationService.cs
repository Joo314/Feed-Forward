using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Devices;
using FeedForward.BLL.DTOs.Notifications;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-20: every event is saved as a Notification row (in-app); email and push follow in the background.
public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly IDeviceTokenRepository _deviceTokenRepository;
    private readonly NotificationOutbox _outbox;

    public NotificationService(INotificationRepository notificationRepository, IDeviceTokenRepository deviceTokenRepository, NotificationOutbox outbox)
    {
        _notificationRepository = notificationRepository;
        _deviceTokenRepository = deviceTokenRepository;
        _outbox = outbox;
    }

    public void Add(int userId, NotificationType type, int? orderId)
    {
        var (title, message) = NotificationTexts.For(type, orderId);
        var notification = new Notification
        {
            UserId = userId,
            OrderId = orderId,
            Type = type,
            Title = title,
            Message = message,
            IsRead = false,
            CreatedAt = DateTimeOffset.UtcNow
        };
        _notificationRepository.Add(notification);
        _outbox.Enqueue(notification);
    }

    public async Task AddForAdminsAsync(NotificationType type, int? orderId)
    {
        foreach (var adminId in await _notificationRepository.GetActiveAdminIdsAsync())
            Add(adminId, type, orderId);
    }

    public async Task<PagedResult<NotificationResponse>> ListMineAsync(int userId, PageRequest request)
    {
        var page = await _notificationRepository.GetUserPageAsync(userId, request.Page, request.PageSize);
        return PagedResult<NotificationResponse>.From(page, request.PageSize, n => n.ToResponse());
    }

    public async Task<ServiceResult> MarkReadAsync(int userId, int notificationId)
    {
        var notification = await _notificationRepository.GetUserNotificationAsync(userId, notificationId);
        if (notification == null)
            return ServiceResult.NotFound();

        notification.IsRead = true;
        await _notificationRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public Task MarkAllReadAsync(int userId) => _notificationRepository.MarkAllReadAsync(userId);

    public async Task RegisterDeviceAsync(int userId, RegisterDeviceRequest request)
    {
        var token = request.Token!.Trim();
        var existing = await _deviceTokenRepository.GetByTokenAsync(token);
        if (existing == null)
            _deviceTokenRepository.Add(new DeviceToken { UserId = userId, Token = token, CreatedAt = DateTimeOffset.UtcNow });
        else if (existing.UserId != userId)
        {
            existing.UserId = userId;
            existing.CreatedAt = DateTimeOffset.UtcNow;
        }

        await _deviceTokenRepository.SaveChangesAsync();
    }

    public async Task<ServiceResult> RemoveDeviceAsync(int userId, string token)
    {
        var existing = await _deviceTokenRepository.GetByTokenAsync(token.Trim());
        if (existing == null || existing.UserId != userId)
            return ServiceResult.NotFound();

        _deviceTokenRepository.Delete(existing);
        await _deviceTokenRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }
}
