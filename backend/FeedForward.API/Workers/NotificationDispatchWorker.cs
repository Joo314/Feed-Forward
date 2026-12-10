using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;

namespace FeedForward.API.Workers;

// FR-20.1: sends saved notifications by email and push a few seconds after the request that created them.
public class NotificationDispatchWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly NotificationOutbox _outbox;
    private readonly ILogger<NotificationDispatchWorker> _logger;

    public NotificationDispatchWorker(IServiceScopeFactory scopeFactory, NotificationOutbox outbox, ILogger<NotificationDispatchWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _outbox = outbox;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var ready = _outbox.TakeSaved(DateTimeOffset.UtcNow);
                if (ready.Count == 0)
                    continue;
                using var scope = _scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<INotificationDispatcher>().DispatchAsync(ready, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Notification dispatch run failed.");
            }
        }
    }
}
