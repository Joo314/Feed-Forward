using FeedForward.BLL.Errors;
using FeedForward.BLL.Services;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-08 refunds Paymob refuses: the timer stops after MaxRefundRefusals, every administrator is told once,
// and an administrator retries by hand with the same idempotency key.
public class RefundRetryTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public RefundRetryTests(TestDatabase database) => _world = new FlowWorld(database);

    // A picked-up order that is not delivered in time fails at +61 minutes and its refund is tried at once.
    private async Task<(int OrderId, int DonorId)> FailedOrderAsync()
    {
        var provider = await _world.ProviderUserAsync();
        var (donorId, _, orderId) = await _world.ReadyOrderAsync();
        await _world.PickedUpAsync(provider, orderId);
        return (orderId, donorId);
    }

    // Runs the timer once a minute from +61 for the given number of runs.
    private async Task RunTimerAsync(int fromMinute, int runs)
    {
        var start = DateTimeOffset.UtcNow;
        for (var i = 0; i < runs; i++)
            await _world.Flow().Timers.RunAsync(start.AddMinutes(fromMinute + i));
    }

    private async Task<List<Refund>> LoadRefundsAsync(int orderId)
    {
        using var context = _world.Services.NewContext();
        return await context.Set<Refund>().AsNoTracking().Where(r => r.OrderId == orderId).ToListAsync();
    }

    private async Task<int> CountNotificationsAsync(int userId, int orderId, NotificationType type)
    {
        using var context = _world.Services.NewContext();
        return await context.Set<Notification>().CountAsync(n => n.UserId == userId && n.OrderId == orderId && n.Type == type);
    }

    private async Task<int> CountGatewayRefundsAsync(int orderId)
    {
        using var context = _world.Services.NewContext();
        var transactionRef = (await context.Payments.AsNoTracking().SingleAsync(p => p.OrderId == orderId && p.TransactionRef != null)).TransactionRef;
        return _world.Gateway.Refunds.Count(r => r.TransactionId == transactionRef);
    }

    [Fact]
    public async Task RefusedRefund_StopsAfterFiveRefusals_AndTellsEachAdminOnce()
    {
        var adminId = await _world.AdminAsync();
        var (orderId, donorId) = await FailedOrderAsync();

        _world.Gateway.RefuseRefunds = true;
        try
        {
            await RunTimerAsync(61, 8);
        }
        finally
        {
            _world.Gateway.RefuseRefunds = false;
        }

        var refund = Assert.Single(await LoadRefundsAsync(orderId));
        Assert.Equal(RefundStatus.NeedsAdmin, refund.Status);
        Assert.Equal(PaymentService.MaxRefundRefusals, refund.Attempts);
        Assert.Equal(OrderStatus.Failed, (await _world.LoadOrderAsync(orderId)).Status);
        Assert.Equal(1, await CountNotificationsAsync(adminId, orderId, NotificationType.RefundFailed));
        Assert.Equal(0, await CountNotificationsAsync(donorId, orderId, NotificationType.OrderRefunded));

        // Paymob works again, but the timer no longer tries: the administrator has to.
        await RunTimerAsync(70, 2);
        Assert.Equal(OrderStatus.Failed, (await _world.LoadOrderAsync(orderId)).Status);
        Assert.Equal(0, await CountGatewayRefundsAsync(orderId));
    }

    [Fact]
    public async Task Outage_IsNotCounted_AndTheTimerWaitsBeforeTryingAgain()
    {
        var (orderId, _) = await FailedOrderAsync();

        _world.Gateway.FailRefunds = true;
        try
        {
            await RunTimerAsync(61, 3);
        }
        finally
        {
            _world.Gateway.FailRefunds = false;
        }

        var refund = Assert.Single(await LoadRefundsAsync(orderId));
        Assert.Equal(RefundStatus.Failed, refund.Status);
        Assert.Equal(0, refund.Attempts);
        Assert.NotNull(refund.NextAttemptAt);

        // Still inside the pause: not tried even though Paymob is back.
        await RunTimerAsync(70, 1);
        Assert.Equal(OrderStatus.Failed, (await _world.LoadOrderAsync(orderId)).Status);

        await RunTimerAsync(61 + (int)PaymentService.OutageRetryDelay.TotalMinutes + 1, 1);
        Assert.Equal(OrderStatus.Refunded, (await _world.LoadOrderAsync(orderId)).Status);
        Assert.Equal(1, await CountGatewayRefundsAsync(orderId));
    }

    [Fact]
    public async Task AdminRetry_AfterTheTimerGaveUp_RefundsOnce_WithTheSameKey()
    {
        var adminId = await _world.AdminAsync();
        var (orderId, donorId) = await FailedOrderAsync();

        _world.Gateway.RefuseRefunds = true;
        try
        {
            await RunTimerAsync(61, PaymentService.MaxRefundRefusals);

            // Retried by hand while Paymob still refuses: refused again, no second admin notification.
            var refused = await _world.Flow().Payments.RetryRefundAsync(orderId);
            Assert.False(refused.Succeeded);
            Assert.Equal(ErrorCodes.RefundRefused, refused.ErrorCode);
        }
        finally
        {
            _world.Gateway.RefuseRefunds = false;
        }
        Assert.Equal(1, await CountNotificationsAsync(adminId, orderId, NotificationType.RefundFailed));

        var retried = await _world.Flow().Payments.RetryRefundAsync(orderId);
        Assert.True(retried.Succeeded);

        var refund = Assert.Single(await LoadRefundsAsync(orderId));
        Assert.Equal(RefundStatus.Succeeded, refund.Status);
        Assert.Equal($"refund-order-{orderId}", refund.IdempotencyKey);
        Assert.Equal(OrderStatus.Refunded, (await _world.LoadOrderAsync(orderId)).Status);
        Assert.Equal(1, await CountNotificationsAsync(donorId, orderId, NotificationType.OrderRefunded));

        // No second refund: neither by a second click nor by the timer.
        var again = await _world.Flow().Payments.RetryRefundAsync(orderId);
        Assert.False(again.Succeeded);
        Assert.Equal(ErrorCodes.InvalidState, again.ErrorCode);
        await RunTimerAsync(90, 2);
        Assert.Equal(1, await CountGatewayRefundsAsync(orderId));
        Assert.Single(await LoadRefundsAsync(orderId));
    }
}
