using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Interfaces;

// Sends saved notifications by email and push (run by NotificationDispatchWorker).
public interface INotificationDispatcher
{
    Task DispatchAsync(IReadOnlyList<Notification> notifications, CancellationToken cancellationToken);
}
