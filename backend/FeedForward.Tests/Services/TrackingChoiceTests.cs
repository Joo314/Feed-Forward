using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// Owner decision 2026-12-25: tracking on → delivery notifications and a refund on failure;
// tracking off → no delivery steps and a failed order's money stays with the platform. Plus the price quote.
public class TrackingChoiceTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public TrackingChoiceTests(TestDatabase database) => _world = new FlowWorld(database);

    private async Task<(int DonorId, int OrderId, int ProviderId)> PickedUpAsync(bool track)
    {
        var provider = await _world.ProviderUserAsync();
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var orderId = await PaidAsync(donor, restaurant, track);
        Assert.True((await _world.Flow().Orders.MarkReadyAsync(restaurant, orderId)).Succeeded);
        await _world.ShiftOrderAsync(orderId, TimeSpan.FromMinutes(-4));
        await _world.PickedUpAsync(provider, orderId);
        return (donor, orderId, provider);
    }

    private async Task<int> PaidAsync(int donor, int restaurant, bool track)
    {
        var meal = await _world.MealAsync(restaurant);
        var placed = await _world.Flow().Orders.PlaceAsync(donor, new PlaceOrderRequest
        {
            RestaurantId = meal.RestaurantId,
            TrackDelivery = track,
            Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 1 } }
        });
        Assert.True(placed.Succeeded);
        await _world.PayAsync(donor, placed.Data!.Id);
        return placed.Data.Id;
    }

    private async Task<List<NotificationType>> DonorNotificationsAsync(int donorId)
    {
        using var context = _world.Services.NewContext();
        return await context.Notifications.AsNoTracking().Where(n => n.UserId == donorId).Select(n => n.Type).ToListAsync();
    }

    [Fact]
    public async Task Tracked_GetsDeliverySteps_AndARefundWhenItFails()
    {
        var (donor, orderId, _) = await PickedUpAsync(track: true);
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(61));

        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);
        Assert.Null(order.KeptByPlatformAt);
        var types = await DonorNotificationsAsync(donor);
        Assert.Contains(NotificationType.OrderAssigned, types);
        Assert.Contains(NotificationType.OrderPickedUp, types);
        Assert.Contains(NotificationType.OrderFailed, types);
        Assert.Contains(NotificationType.OrderRefunded, types);
        Assert.DoesNotContain(NotificationType.OrderMoneyKept, types);
    }

    [Fact]
    public async Task Untracked_FailedAfterPickup_IsKeptOnce_WithoutARefund_AndTheRestaurantKeepsItsMoney()
    {
        var before = await _world.Flow().Monitoring.GetPlatformFundAsync();
        var (donor, orderId, _) = await PickedUpAsync(track: false);
        var refunds = _world.Gateway.Refunds.Count;

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(61));
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddMinutes(62));

        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Failed, order.Status);
        Assert.NotNull(order.KeptByPlatformAt);
        Assert.Equal(refunds, _world.Gateway.Refunds.Count);

        var types = await DonorNotificationsAsync(donor);
        Assert.Equal(new[] { NotificationType.OrderMoneyKept, NotificationType.OrderPaid }, types.OrderBy(t => t.ToString()));

        var after = await _world.Flow().Monitoring.GetPlatformFundAsync();
        Assert.Equal(before.Orders + 1, after.Orders);
        Assert.Equal(order.DeliveryShare, after.Amount - before.Amount);
    }

    [Fact]
    public async Task Untracked_FailedBeforePickup_KeepsEverythingButTheGatewayFee()
    {
        var before = await _world.Flow().Monitoring.GetPlatformFundAsync();
        var orderId = await PaidAsync(await _world.DonorAsync(), await _world.RestaurantUserAsync(), track: false);

        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow.AddDays(1));

        var order = await _world.LoadOrderAsync(orderId);
        Assert.NotNull(order.KeptByPlatformAt);
        var after = await _world.Flow().Monitoring.GetPlatformFundAsync();
        Assert.Equal(order.TotalAmount - order.GatewayFee, after.Amount - before.Amount);
    }

    [Fact]
    public async Task Untracked_StillHearsThatTheMealsArrived()
    {
        var provider = await _world.ProviderUserAsync();
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var orderId = await PaidAsync(donor, restaurant, track: false);
        await _world.Flow().Orders.MarkReadyAsync(restaurant, orderId);
        await _world.ShiftOrderAsync(orderId, TimeSpan.FromMinutes(-4));
        await _world.ApprovedAsync(provider, orderId);

        var types = await DonorNotificationsAsync(donor);
        Assert.Contains(NotificationType.OrderDelivered, types);
        Assert.DoesNotContain(NotificationType.OrderAssigned, types);
    }

    [Fact]
    public async Task Quote_TakesTheFeesOutOfTheAmount_AndTheOrderCostsTheSame()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), quantity: 50, price: 50m);

        var quote = (await _world.Flow().Orders.QuotePriceAsync(new PriceQuoteRequest { MealId = meal.Id, Amount = 500m })).Data!;
        var oneMore = (await _world.Flow().Orders.QuotePriceAsync(new PriceQuoteRequest { MealId = meal.Id, Quantity = quote.Quantity + 1 })).Data!;

        Assert.Equal(0m, quote.Breakdown.PlatformShare);
        Assert.True(quote.Breakdown.TotalAmount <= 500m);
        Assert.True(oneMore.Breakdown.TotalAmount > 500m);
        Assert.Equal(500m, quote.Breakdown.TotalAmount + quote.Unspent);
        Assert.Equal(quote.Breakdown.TotalAmount, (await _world.OrderAsync(await _world.DonorAsync(), meal, quote.Quantity)).Breakdown.TotalAmount);
    }

    [Fact]
    public async Task Quote_RespectsTheWantedMealsAndTheStock_AndReportsATooSmallAmount()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), quantity: 3, price: 50m);
        var orders = _world.Flow().Orders;

        Assert.Equal(2, (await orders.QuotePriceAsync(new PriceQuoteRequest { MealId = meal.Id, Amount = 1000m, Quantity = 2 })).Data!.Quantity);
        Assert.Equal(3, (await orders.QuotePriceAsync(new PriceQuoteRequest { MealId = meal.Id, Amount = 1000m })).Data!.Quantity);
        var small = (await orders.QuotePriceAsync(new PriceQuoteRequest { MealId = meal.Id, Amount = 10m })).Data!;
        Assert.Equal(0, small.Quantity);
        Assert.Equal(50m, small.Breakdown.MealsTotal);
        Assert.Equal(ErrorCodes.OutOfStock, (await orders.QuotePriceAsync(new PriceQuoteRequest { MealId = meal.Id, Quantity = 4 })).ErrorCode);
    }
}
