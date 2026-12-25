using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-07 timers and BR-08 refunds (SRS §4: T2, T5, T6, T13, T19).
public class OrderTimerServiceTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public OrderTimerServiceTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task UnpaidOrder_IsCancelledAfterPaymentTimeout_AndStockReturns()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), quantity: 1);
        var order = await _world.OrderAsync(await _world.DonorAsync(), meal);

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal(OrderStatus.PendingPayment, (await _world.LoadOrderAsync(order.Id)).Status);

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(11));
        Assert.Equal(OrderStatus.Cancelled, (await _world.LoadOrderAsync(order.Id)).Status);
        Assert.Equal(1, await _world.LoadMealQuantityAsync(meal.Id));
    }

    [Fact]
    public async Task ReadyOrder_NotAccepted_IsReassigned_WithANewRound()
    {
        await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(16));

        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Reassigned, order.Status);
        Assert.Equal(1, order.AttemptCount);
    }

    [Fact]
    public async Task AssignedOrder_NotPickedUp_IsReassigned_AndTheDeliveryExpires()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.Flow().Deliveries.AcceptAsync(provider, orderId, new AcceptOrderRequest());

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(31));

        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Reassigned, order.Status);
        Assert.Equal(DeliveryStatus.Expired, order.Deliveries.Single().Status);
    }

    [Fact]
    public async Task PickedUpOrder_NotDelivered_Fails_FlagsTheProvider_AndRefunds()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.PickedUpAsync(provider, orderId);

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(61));

        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);
        Assert.Equal(DeliveryStatus.Failed, order.Deliveries.Single().Status);
        Assert.Contains(_world.Gateway.Refunds, r => r.Amount == order.TotalAmount);

        using var context = _world.Services.NewContext();
        Assert.True((await context.DeliveryProviders.AsNoTracking().SingleAsync(p => p.UserId == provider)).IsFlagged);
    }

    [Fact]
    public async Task FailedRefund_AfterAnOutage_IsRetriedAfterThePause()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.PickedUpAsync(provider, orderId);

        _world.Gateway.FailRefunds = true;
        try
        {
            await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(61));
            Assert.Equal(OrderStatus.Failed, (await _world.LoadOrderAsync(orderId)).Status);
        }
        finally
        {
            _world.Gateway.FailRefunds = false;
        }

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(61 + FeedForward.BLL.Services.PaymentService.OutageRetryDelay.TotalMinutes + 1));
        Assert.Equal(OrderStatus.Refunded, (await _world.LoadOrderAsync(orderId)).Status);
    }
}
