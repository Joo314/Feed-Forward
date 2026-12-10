using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Notifications;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-20.1 (in-app part): every event is saved as a Notification row. Email and push come in cycle 3 (F24).
public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;

    public NotificationService(INotificationRepository notificationRepository) => _notificationRepository = notificationRepository;

    public void Add(int userId, NotificationType type, int? orderId)
    {
        var (title, message) = NotificationTexts.For(type, orderId);
        _notificationRepository.Add(new Notification
        {
            UserId = userId,
            OrderId = orderId,
            Type = type,
            Title = title,
            Message = message,
            IsRead = false,
            CreatedAt = DateTimeOffset.UtcNow
        });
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
}
