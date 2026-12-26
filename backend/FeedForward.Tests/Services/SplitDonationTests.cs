using FeedForward.BLL.DTOs.Donations;
using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Payments;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Validators;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// FR-30, BR-02b, BR-05, BR-08, BR-15: one payment, one order per restaurant.
public class SplitDonationTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public SplitDonationTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task One_payment_pays_every_order_and_a_failed_one_is_refunded_alone()
    {
        var (donor, donation, meals) = await PlacedAsync();
        Assert.Equal(DonationStatus.Pending, donation.Status);
        Assert.Equal(donation.TotalAmount, donation.Orders.Sum(o => o.Breakdown.TotalAmount));
        Assert.Equal(donation.GatewayFee, donation.Orders.Sum(o => o.Breakdown.GatewayFee));
        Assert.Equal(3, await _world.LoadMealQuantityAsync(meals[0].Id));

        // Its orders cannot be paid or cancelled one by one.
        Assert.Equal(ErrorCodes.InvalidState, (await _world.Flow().Payments.StartAsync(donor, donation.Orders[0].Id)).ErrorCode);
        Assert.Equal(ErrorCodes.InvalidState, (await _world.Flow().Orders.CancelAsync(donor, donation.Orders[0].Id)).ErrorCode);

        Assert.Equal(WebhookOutcome.DonationPaid, await PayAsync(donor, donation));
        Assert.Equal(donation.TotalAmount, _world.Gateway.Checkouts[^1].Amount);
        var paid = await GetAsync(donor, donation.Id);
        Assert.Equal(DonationStatus.Active, paid.Status);
        Assert.All(paid.Orders, o => Assert.Equal(OrderStatus.Paid, o.Status));
        using (var context = _world.Services.NewContext())
            Assert.Equal(2, await context.Payouts.CountAsync(p => p.Order.DonationId == donation.Id));

        // The first restaurant never prepared its meals: only its part goes back.
        using (var context = _world.Services.NewContext())
            await context.Meals.Where(m => m.Id == meals[0].Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.PickupUntil, DateTimeOffset.UtcNow.AddMinutes(-1)));
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow);
        var partial = await GetAsync(donor, donation.Id);
        Assert.Equal(DonationStatus.PartiallyRefunded, partial.Status);
        Assert.Equal(new[] { OrderStatus.Refunded, OrderStatus.Paid }, partial.Orders.Select(o => o.Status));
        Assert.Equal(donation.Orders[0].Breakdown.TotalAmount, Assert.Single(_world.Gateway.Refunds).Amount);
        using (var context = _world.Services.NewContext())
        {
            Assert.Equal(PaymentStatus.PartiallyRefunded, (await context.Payments.SingleAsync(p => p.DonationId == donation.Id)).Status);
            Assert.Equal(DonationStatus.PartiallyRefunded, (await context.Donations.SingleAsync(d => d.Id == donation.Id)).Status);
        }
    }

    [Fact]
    public async Task Delivering_every_order_completes_the_donation()
    {
        var (donor, donation, meals) = await PlacedAsync();
        await PayAsync(donor, donation);
        var provider = await _world.ProviderUserAsync();
        foreach (var order in donation.Orders)
        {
            var restaurantUser = (await _world.LoadOrderAsync(order.Id)).Restaurant.UserId;
            Assert.True((await _world.Flow().Orders.MarkReadyAsync(restaurantUser, order.Id)).Succeeded);
            await _world.ShiftOrderAsync(order.Id, TimeSpan.FromMinutes(-4));
            await _world.ApprovedAsync(provider, order.Id);
        }
        Assert.Equal(DonationStatus.Completed, (await GetAsync(donor, donation.Id)).Status);
        using var context = _world.Services.NewContext();
        Assert.Equal(DonationStatus.Completed, (await context.Donations.SingleAsync(d => d.Id == donation.Id)).Status);
    }

    [Fact]
    public async Task Cancel_and_timeout_release_every_meal_and_a_late_payment_goes_back_in_full()
    {
        var (donor, donation, meals) = await PlacedAsync();
        var page = (await _world.Flow().Payments.StartDonationAsync(donor, donation.Id)).Data!.PaymentUrl.Split('/').Last();
        foreach (var order in donation.Orders)
            await _world.ShiftOrderAsync(order.Id, TimeSpan.FromMinutes(-11));
        await _world.Flow().Timers.RunAsync(DateTimeOffset.UtcNow);
        Assert.Equal(DonationStatus.Failed, (await GetAsync(donor, donation.Id)).Status);
        foreach (var meal in meals)
            Assert.Equal(5, await _world.LoadMealQuantityAsync(meal.Id));

        var body = _world.Gateway.QueueWebhook(page, donation.TotalAmount);
        Assert.Equal(WebhookOutcome.LatePaymentRefunded, (await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac)).Data);
        Assert.Equal(donation.TotalAmount, _world.Gateway.Refunds.Sum(r => r.Amount));

        var (secondDonor, second, _) = await PlacedAsync();
        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().SplitDonations.CancelAsync(donor, second.Id)).ErrorCode);
        Assert.Equal(DonationStatus.Failed, (await _world.Flow().SplitDonations.CancelAsync(secondDonor, second.Id)).Data!.Status);
        Assert.Equal(ErrorCodes.InvalidState, (await _world.Flow().Payments.StartDonationAsync(secondDonor, second.Id)).ErrorCode);
    }

    [Fact]
    public async Task Nothing_is_reserved_when_one_part_is_wrong()
    {
        var donor = await _world.DonorAsync();
        var a = await MealAsync(50m);
        var b = await MealAsync(60m);
        async Task<string?> PlaceAsync(PlaceDonationRequest request) => (await _world.Flow().SplitDonations.PlaceAsync(donor, request)).ErrorCode;

        Assert.Equal(ErrorCodes.OutOfStock, await PlaceAsync(await RequestAsync((a, 2), (b, 6))));
        var wrongPrice = await RequestAsync((a, 2), (b, 2));
        wrongPrice.ExpectedTotal = 1m;
        Assert.Equal(ErrorCodes.TotalChanged, await PlaceAsync(wrongPrice));
        var overBudget = await RequestAsync((a, 2), (b, 2));
        overBudget.Budget = 50m;
        overBudget.ExpectedTotal = 1m;
        Assert.Equal(ErrorCodes.TotalChanged, await PlaceAsync(overBudget));
        var mixed = await RequestAsync((a, 2), (b, 2));
        mixed.Orders[0].RestaurantId = b.RestaurantId;
        mixed.Orders[1].RestaurantId = a.RestaurantId;
        Assert.Equal(ErrorCodes.MixedRestaurants, await PlaceAsync(mixed));
        Assert.Equal(5, await _world.LoadMealQuantityAsync(a.Id));

        var twice = await RequestAsync((a, 1), (a, 1));
        Assert.Contains(new PlaceDonationRequestValidator().Validate(twice).Errors, e => e.ErrorCode == ErrorCodes.DuplicateItem);
        Assert.False(new PlaceDonationRequestValidator().Validate(new PlaceDonationRequest()).IsValid);
    }

    private async Task<(int Donor, DonationResponse Donation, MealResponse[] Meals)> PlacedAsync()
    {
        var donor = await _world.DonorAsync();
        var meals = new[] { await MealAsync(50m), await MealAsync(60m) };
        var request = await RequestAsync((meals[0], 2), (meals[1], 3));
        Assert.True(new PlaceDonationRequestValidator().Validate(request).IsValid);
        // The first try carries a wrong total; the answer gives the right one (FR-11).
        var refused = await _world.Flow().SplitDonations.PlaceAsync(donor, request);
        Assert.Equal(ErrorCodes.TotalChanged, refused.ErrorCode);
        request.ExpectedTotal = (decimal)refused.Extensions!["newTotal"]!;
        var placed = await _world.Flow().SplitDonations.PlaceAsync(donor, request);
        Assert.True(placed.Succeeded, placed.ErrorCode);
        return (donor, placed.Data!, meals);
    }

    private async Task<PlaceDonationRequest> RequestAsync(params (MealResponse Meal, int Quantity)[] parts)
    {
        using var context = _world.Services.NewContext();
        return new PlaceDonationRequest
        {
            AreaId = (await context.Areas.FirstAsync(a => a.IsActive)).Id,
            Budget = 5000m,
            ExpectedTotal = 1m,
            Orders = parts.Select(p => new DonationOrderRequest
            {
                RestaurantId = p.Meal.RestaurantId,
                Items = { new OrderItemRequest { MealId = p.Meal.Id, Quantity = p.Quantity } }
            }).ToList()
        };
    }

    private async Task<WebhookOutcome> PayAsync(int donor, DonationResponse donation)
    {
        var start = await _world.Flow().Payments.StartDonationAsync(donor, donation.Id);
        Assert.True(start.Succeeded, start.ErrorCode);
        var body = _world.Gateway.QueueWebhook(start.Data!.PaymentUrl.Split('/').Last(), donation.TotalAmount);
        return (await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac)).Data;
    }

    private async Task<DonationResponse> GetAsync(int donor, int id) => (await _world.Flow().SplitDonations.GetAsync(donor, id)).Data!;

    private async Task<MealResponse> MealAsync(decimal price) => await _world.MealAsync(await _world.RestaurantUserAsync(), price);
}
