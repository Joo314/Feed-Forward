using FeedForward.BLL.Interfaces;

namespace FeedForward.API.Workers;

// BR-21: sends due payouts every minute while Paymob Payouts is configured.
public class PayoutWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PayoutWorker> _logger;

    public PayoutWorker(IServiceScopeFactory scopeFactory, ILogger<PayoutWorker> logger)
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
                var handled = await scope.ServiceProvider.GetRequiredService<IPayoutService>().SendDueAsync(DateTimeOffset.UtcNow, stoppingToken);
                if (handled > 0)
                    _logger.LogInformation("Payout run handled {Count} payouts.", handled);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Payout run failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
