using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;

namespace FeedForward.Tests.Services;

// BR-02, BR-03, BR-05, FR-10.1, FR-10.3, FR-11, FR-12.
public class OrderServiceTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public OrderServiceTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task Place_PricesWithCurrentFees_AndReservesStock()
    {
        var donor = await _world.DonorAsync();
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), price: 200m, quantity: 2);

        var order = await _world.OrderAsync(donor, meal, quantity: 2);

        Assert.Equal(OrderStatus.PendingPayment, order.Status);
        Assert.Equal(400m, order.Breakdown.MealsTotal);
        // No drop-off area → the minimum 20 points (1 point = 1 EGP).
        Assert.Equal(20m, order.Breakdown.DeliveryShare);
        Assert.Equal(PricingCalculator.CalculateWithDeliveryShare(400m, 20m, 0, 2.75m, 3).TotalAmount, order.Breakdown.TotalAmount);
        Assert.NotNull(order.PaymentExpiresAt);

        var saved = await _world.LoadOrderAsync(order.Id);
        Assert.Equal(0, saved.OrderItems.First().Meal.QuantityAvailable);
        Assert.Equal(MealStatus.SoldOut, saved.OrderItems.First().Meal.Status);
        Assert.Equal(2.7500m, saved.GatewayPercent);
    }

    [Fact]
    public async Task Place_MoreThanStock_IsOutOfStock()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), quantity: 1);

        var result = await _world.Flow().Orders.PlaceAsync(await _world.DonorAsync(), new PlaceOrderRequest
        {
            RestaurantId = meal.RestaurantId, Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 2 } }
        });

        Assert.Equal(ErrorCodes.OutOfStock, result.ErrorCode);
    }

    [Fact]
    public async Task Place_WithOldTotal_Returns409TotalChanged_WithNewBreakdown()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), price: 100m);

        var result = await _world.Flow().Orders.PlaceAsync(await _world.DonorAsync(), new PlaceOrderRequest
        {
            RestaurantId = meal.RestaurantId, ExpectedTotal = 100m, Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 1 } }
        });

        Assert.Equal(ErrorCodes.TotalChanged, result.ErrorCode);
        var breakdown = Assert.IsType<PriceBreakdownResponse>(result.Extensions!["newBreakdown"]);
        Assert.Equal(PricingCalculator.CalculateWithDeliveryShare(100m, 20m, 0, 2.75m, 3).TotalAmount, breakdown.TotalAmount);
        Assert.Equal(5, (await _world.LoadMealQuantityAsync(meal.Id)));
    }

    [Fact]
    public async Task Place_MealEndingBefore45Minutes_IsRejected()
    {
        var restaurant = await _world.RestaurantUserAsync();
        var result = await _world.Flow().Meals.CreateAsync(restaurant, new FeedForward.BLL.DTOs.Meals.CreateMealRequest
        {
            Name = "x", OriginalPrice = 20, DiscountedPrice = 10, Quantity = 2,
            PickupFrom = DateTimeOffset.UtcNow, PickupUntil = DateTimeOffset.UtcNow.AddMinutes(30)
        }, null);

        var order = await _world.Flow().Orders.PlaceAsync(await _world.DonorAsync(), new PlaceOrderRequest
        {
            RestaurantId = result.Data!.RestaurantId, Items = { new OrderItemRequest { MealId = result.Data.Id, Quantity = 1 } }
        });

        Assert.Equal(ErrorCodes.PickupTooSoon, order.ErrorCode);
    }

    [Fact]
    public async Task Place_MealsFromTwoRestaurants_IsRejected()
    {
        var a = await _world.MealAsync(await _world.RestaurantUserAsync());
        var b = await _world.MealAsync(await _world.RestaurantUserAsync());

        var result = await _world.Flow().Orders.PlaceAsync(await _world.DonorAsync(), new PlaceOrderRequest
        {
            RestaurantId = a.RestaurantId,
            Items = { new OrderItemRequest { MealId = a.Id, Quantity = 1 }, new OrderItemRequest { MealId = b.Id, Quantity = 1 } }
        });

        Assert.Equal(ErrorCodes.MixedRestaurants, result.ErrorCode);
    }

    [Fact]
    public async Task Cancel_ReleasesStock_AndOnlyOnce()
    {
        var donor = await _world.DonorAsync();
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), quantity: 1);
        var order = await _world.OrderAsync(donor, meal);

        var cancelled = await _world.Flow().Orders.CancelAsync(donor, order.Id);
        var again = await _world.Flow().Orders.CancelAsync(donor, order.Id);

        Assert.Equal(OrderStatus.Cancelled, cancelled.Data!.Status);
        Assert.Equal(ErrorCodes.InvalidState, again.ErrorCode);
        Assert.Equal(1, await _world.LoadMealQuantityAsync(meal.Id));
    }

    [Fact]
    public async Task OtherDonor_CannotSeeOrCancelTheOrder()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync());
        var order = await _world.OrderAsync(await _world.DonorAsync(), meal);
        var stranger = await _world.DonorAsync();

        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Orders.GetAsync(stranger, UserRole.Donor, order.Id)).ErrorCode);
        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Orders.CancelAsync(stranger, order.Id)).ErrorCode);
    }

    [Fact]
    public async Task UnpaidOrder_CannotBeMarkedReady()
    {
        var restaurant = await _world.RestaurantUserAsync();
        var order = await _world.OrderAsync(await _world.DonorAsync(), await _world.MealAsync(restaurant));

        var result = await _world.Flow().Orders.MarkReadyAsync(restaurant, order.Id);

        Assert.Equal(ErrorCodes.InvalidState, result.ErrorCode);
    }

    [Fact]
    public async Task Place_WithAnArea_PricesTheDeliveryByRoadDistance()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync(), price: 100m);
        var area = (await _world.Flow().Monitoring.AddAreaAsync(new AreaRequest { NameAr = "منطقة", NameEn = "Area", Latitude = 30.00m, Longitude = 31.25m })).Data!;

        var quote = await _world.Flow().Orders.QuoteDeliveryAsync(meal.RestaurantId, area.Id);
        var result = await _world.Flow().Orders.PlaceAsync(await _world.DonorAsync(), new PlaceOrderRequest
        {
            RestaurantId = meal.RestaurantId, AreaId = area.Id, Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 1 } }
        });

        // Restaurant (29.96, 31.25) → area (30.00, 31.25): 5.78 road km → 15 + 29 = 44 points = 44 EGP.
        Assert.Equal(5.78m, quote.Data!.DistanceKm);
        Assert.Equal(44, quote.Data.DeliveryPoints);
        Assert.Equal(44m, quote.Data.DeliveryFee);
        Assert.Equal(44m, result.Data!.Breakdown.DeliveryShare);
        Assert.Equal(44, result.Data.Breakdown.DeliveryPoints);
        var saved = await _world.LoadOrderAsync(result.Data.Id);
        Assert.Equal(area.Id, saved.DropoffAreaId);
        Assert.Equal(44, saved.DeliveryPoints);
        Assert.Equal(1m, saved.PointValue);
    }

    [Fact]
    public async Task Place_WithAnUnknownArea_IsRefused_AndReservesNothing()
    {
        var meal = await _world.MealAsync(await _world.RestaurantUserAsync());

        var result = await _world.Flow().Orders.PlaceAsync(await _world.DonorAsync(), new PlaceOrderRequest
        {
            RestaurantId = meal.RestaurantId, AreaId = int.MaxValue, Items = { new OrderItemRequest { MealId = meal.Id, Quantity = 1 } }
        });

        Assert.Equal(ErrorCodes.AreaNotAvailable, result.ErrorCode);
        Assert.Equal(5, await _world.LoadMealQuantityAsync(meal.Id));
    }
}
