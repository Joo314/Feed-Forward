using System.Collections.Concurrent;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Helpers;

// In-memory list of notifications to send by email / push once their row is saved (FR-20.1).
// Singleton. A notification whose request never saved (Id still 0 after a minute) is dropped: nothing is sent
// for a change that was rolled back, and a sending failure never rolls back the order change.
public class NotificationOutbox
{
    public static readonly TimeSpan SaveGrace = TimeSpan.FromMinutes(1);

    private readonly ConcurrentQueue<(Notification Notification, DateTimeOffset QueuedAt)> _queue = new();

    public void Enqueue(Notification notification) => _queue.Enqueue((notification, DateTimeOffset.UtcNow));

    // The saved notifications ready to send; unsaved recent ones stay queued.
    public List<Notification> TakeSaved(DateTimeOffset now)
    {
        var ready = new List<Notification>();
        var keep = new List<(Notification, DateTimeOffset)>();
        while (_queue.TryDequeue(out var item))
        {
            if (item.Notification.Id > 0)
                ready.Add(item.Notification);
            else if (now - item.QueuedAt < SaveGrace)
                keep.Add(item);
        }
        foreach (var item in keep)
            _queue.Enqueue(item);
        return ready;
    }
}
