using FeedForward.BLL.DTOs.Funds;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Payments;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Services;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-16 (donate to a restaurant), BR-17 (fund, credit, advance), BR-18 (restaurant-sent orders), BR-21 (payouts).
public class RestaurantFundTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public RestaurantFundTests(TestDatabase database) => _world = new FlowWorld(database);

    private async Task<int> RestaurantIdAsync(int userId)
    {
        using var context = _world.Services.NewContext();
        return (await context.Restaurants.AsNoTracking().SingleAsync(r => r.UserId == userId)).Id;
    }

    private async Task<LedgerResponse> LedgerAsync(int restaurantUserId) =>
        (await _world.Flow().Ledger.GetMineAsync(restaurantUserId, new ListLedgerRequest { PageSize = 50 })).Data!;

    // Starts a donation and delivers the webhook; returns the webhook body (to replay it).
    private async Task<string> DonateAsync(int donor, int restaurantUserId, decimal amount)
    {
        var started = await _world.Flow().Donations.StartAsync(donor, await RestaurantIdAsync(restaurantUserId),
            new CreateRestaurantDonationRequest { Amount = amount });
        Assert.True(started.Succeeded, started.ErrorCode);
        Assert.Equal(0m, started.Data!.PlatformAmount);
        var body = _world.Gateway.QueueWebhook(started.Data!.PaymentUrl.Split('/').Last(), amount);
        var result = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);
        Assert.Equal(WebhookOutcome.DonationPaid, result.Data);
        return body;
    }

    [Fact]
    public void Split_AddsUpToTheAmount()
    {
        var split = PricingCalculator.SplitDonation(500m, 10m, 1m, 2.75m, 3m);
        Assert.Equal(50m, split.DeliveryAmount);
        Assert.Equal(5m, split.PlatformAmount);
        Assert.Equal(16.75m, split.GatewayFee);
        Assert.Equal(500m, split.DeliveryAmount + split.PlatformAmount + split.GatewayFee + split.MealsAmount);
    }

    [Fact]
    public async Task TooSmallAmount_IsRefused()
    {
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var result = await _world.Flow().Donations.StartAsync(donor, await RestaurantIdAsync(restaurant), new CreateRestaurantDonationRequest { Amount = 3m });
        Assert.Equal(ErrorCodes.AmountTooSmall, result.ErrorCode);
    }

    [Fact]
    public async Task PaidDonation_FillsFundAndCredit_Once()
    {
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var body = await DonateAsync(donor, restaurant, 500m);

        var replay = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);
        Assert.Equal(WebhookOutcome.DuplicateIgnored, replay.Data);

        var ledger = await LedgerAsync(restaurant);
        var split = PricingCalculator.SplitDonation(500m, 10m, 0m, 2.75m, 3m);
        Assert.Equal(split.DeliveryAmount, ledger.DeliveryFund);
        Assert.Equal(split.MealsAmount, ledger.MealCredit);
        Assert.Equal(2, ledger.Entries.TotalCount);
    }

    [Fact]
    public async Task CreditOrder_NeedsEnoughCredit_AndTakesIt()
    {
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var meal = await _world.MealAsync(restaurant, price: 100m);
        var request = new PlaceRestaurantOrderRequest
        {
            Source = OrderSource.RestaurantCredit,
            Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 2 } }
        };

        Assert.Equal(ErrorCodes.InsufficientCredit, (await _world.Flow().Orders.PlaceForRestaurantAsync(restaurant, request)).ErrorCode);

        await DonateAsync(donor, restaurant, 500m);
        var placed = await _world.Flow().Orders.PlaceForRestaurantAsync(restaurant, request);

        Assert.True(placed.Succeeded);
        Assert.Equal(OrderStatus.Paid, placed.Data!.Status);
        Assert.Equal(0m, placed.Data.Breakdown.PlatformShare);
        Assert.Equal(0m, placed.Data.Breakdown.GatewayFee);
        Assert.Equal(PricingCalculator.SplitDonation(500m, 10m, 0m, 2.75m, 3m).MealsAmount - 200m, (await LedgerAsync(restaurant)).MealCredit);
    }

    [Fact]
    public async Task FailedCreditOrder_BeforePickup_GivesTheCreditBack()
    {
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var meal = await _world.MealAsync(restaurant, price: 100m);
        await DonateAsync(donor, restaurant, 500m);
        var creditBefore = (await LedgerAsync(restaurant)).MealCredit;
        var placed = await _world.Flow().Orders.PlaceForRestaurantAsync(restaurant, new PlaceRestaurantOrderRequest
        {
            Source = OrderSource.RestaurantCredit,
            Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 1 } }
        });

        await EndPickupWindowAsync(meal.Id);
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow);
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow);

        Assert.Equal(OrderStatus.Refunded, (await _world.LoadOrderAsync(placed.Data!.Id)).Status);
        Assert.Equal(creditBefore, (await LedgerAsync(restaurant)).MealCredit);
    }

    [Fact]
    public async Task FailedSurplusOrder_JustEndsFailed()
    {
        var restaurant = await _world.RestaurantUserAsync();
        var meal = await _world.MealAsync(restaurant, price: 100m);
        var placed = await _world.Flow().Orders.PlaceForRestaurantAsync(restaurant, new PlaceRestaurantOrderRequest
        {
            Source = OrderSource.RestaurantSurplus,
            Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 1 } }
        });

        await EndPickupWindowAsync(meal.Id);
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow);

        Assert.Equal(OrderStatus.Failed, (await _world.LoadOrderAsync(placed.Data!.Id)).Status);
    }

    [Fact]
    public async Task RestaurantOrder_ProviderPaidFromTheFund_ShortfallIsAnAdvance_RepaidFirst()
    {
        var provider = await _world.ProviderUserAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var meal = await _world.MealAsync(restaurant, price: 100m);
        var placed = await _world.Flow().Orders.PlaceForRestaurantAsync(restaurant, new PlaceRestaurantOrderRequest
        {
            Source = OrderSource.RestaurantSurplus,
            Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 2 } }
        });
        var orderId = placed.Data!.Id;
        Assert.True((await _world.Flow().Orders.MarkReadyAsync(restaurant, orderId)).Succeeded);
        await _world.ShiftOrderAsync(orderId, TimeSpan.FromMinutes(-4));
        await _world.ApprovedAsync(provider, orderId);

        // Empty fund: the whole DeliveryShare (20) is an Advance; no restaurant payout for surplus.
        var ledger = await LedgerAsync(restaurant);
        Assert.Equal(0m, ledger.DeliveryFund);
        Assert.Equal(20m, ledger.Advance);
        using (var context = _world.Services.NewContext())
        {
            var payout = await context.Payouts.AsNoTracking().SingleAsync(p => p.OrderId == orderId);
            Assert.Equal(PayeeType.DeliveryProvider, payout.PayeeType);
            Assert.Equal(20m, payout.Amount);
            Assert.True(payout.DueAt <= DateTimeOffset.UtcNow);
        }

        // The next donation repays the advance before filling the fund.
        await DonateAsync(await _world.DonorAsync(), restaurant, 500m);
        ledger = await LedgerAsync(restaurant);
        Assert.Equal(0m, ledger.Advance);
        Assert.Equal(PricingCalculator.SplitDonation(500m, 10m, 0m, 2.75m, 3m).DeliveryAmount - 20m, ledger.DeliveryFund);
    }

    private async Task EndPickupWindowAsync(int mealId)
    {
        using var context = _world.Services.NewContext();
        var meal = await context.Meals.SingleAsync(m => m.Id == mealId);
        meal.PickupFrom = DateTimeOffset.UtcNow.AddHours(-3);
        meal.PickupUntil = DateTimeOffset.UtcNow.AddMinutes(-1);
        await context.SaveChangesAsync();
    }
}
