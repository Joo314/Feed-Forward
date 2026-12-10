using FeedForward.BLL.Interfaces;

namespace FeedForward.API.Workers;

// BR-07 / FR-19: runs the order timers every minute, each run in its own scope (own DbContext).
public class OrderTimerWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderTimerWorker> _logger;

    public OrderTimerWorker(IServiceScopeFactory scopeFactory, ILogger<OrderTimerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var changed = await scope.ServiceProvider.GetRequiredService<IOrderTimerService>().RunAsync(DateTimeOffset.UtcNow);
                if (changed > 0)
                    _logger.LogInformation("Order timers changed {Count} orders.", changed);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Order timer run failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
