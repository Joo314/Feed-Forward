using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<PageData<Notification>> GetUserPageAsync(int userId, int page, int pageSize);
    Task<List<int>> GetActiveAdminIdsAsync();

    Task<Notification?> GetUserNotificationAsync(int userId, int notificationId);
    Task<int> MarkAllReadAsync(int userId);
}
