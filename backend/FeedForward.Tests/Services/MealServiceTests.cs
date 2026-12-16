using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Services;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;

namespace FeedForward.Tests.Services;

// FR-05, FR-06, FR-08.
public class MealServiceTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public MealServiceTests(TestDatabase database) => _world = new FlowWorld(database);

    private static CreateMealRequest Request(int minutesOpen = 240) => new()
    {
        Name = "فول وطعمية",
        OriginalPrice = 60,
        DiscountedPrice = 30,
        Quantity = 3,
        PickupFrom = DateTimeOffset.UtcNow,
        PickupUntil = DateTimeOffset.UtcNow.AddMinutes(minutesOpen)
    };

    [Fact]
    public async Task PendingRestaurant_CannotListMeals()
    {
        var userId = await _world.RestaurantUserAsync(approve: false);

        var result = await _world.Flow().Meals.CreateAsync(userId, Request(), null);

        Assert.Equal(ErrorCodes.AccountNotApproved, result.ErrorCode);
    }

    [Fact]
    public async Task ApprovedRestaurant_ListsMeal_WithImage_AndShortWindowWarning()
    {
        var userId = await _world.RestaurantUserAsync();

        var result = await _world.Flow().Meals.CreateAsync(userId, Request(minutesOpen: 30), FakeFileStorage.Jpeg());

        Assert.True(result.Succeeded);
        Assert.Equal(MealStatus.Available, result.Data!.Status);
        Assert.Equal(3, result.Data.QuantityAvailable);
        Assert.StartsWith("https://img.test/", result.Data.ImageUrl);
        Assert.Contains(MealService.ShortPickupWindowWarning, result.Data.Warnings);
    }

    [Fact]
    public async Task BadImage_IsRejected()
    {
        var userId = await _world.RestaurantUserAsync();

        var result = await _world.Flow().Meals.CreateAsync(userId, Request(), FakeFileStorage.NotAnImage());

        Assert.Equal(ErrorCodes.FileTypeNotAllowed, result.ErrorCode);
    }

    [Fact]
    public async Task DamagedImage_IsRejected_AsInvalidImage()
    {
        var userId = await _world.RestaurantUserAsync();
        _world.Storage.RejectsImages = true;

        var result = await _world.Flow().Meals.CreateAsync(userId, Request(), FakeFileStorage.Jpeg());

        Assert.Equal(ErrorCodes.ImageInvalid, result.ErrorCode);
    }

    [Fact]
    public async Task Search_HidesMealsThatEndBeforeTheLeadTime()
    {
        var restaurant = await _world.RestaurantUserAsync();
        var orderable = await _world.MealAsync(restaurant);
        var tooSoon = await _world.Flow().Meals.CreateAsync(restaurant, Request(minutesOpen: 30), null);
        Assert.True(tooSoon.Succeeded);

        var page = await _world.Flow().Meals.SearchAvailableAsync(new ListMealsRequest { RestaurantId = orderable.RestaurantId });

        Assert.Equal(orderable.Id, Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task AnotherRestaurant_CannotEditMyMeal()
    {
        var owner = await _world.RestaurantUserAsync();
        var other = await _world.RestaurantUserAsync();
        var meal = await _world.MealAsync(owner);

        var result = await _world.Flow().Meals.UpdateAsync(other, meal.Id, new UpdateMealRequest
        {
            Name = "x", OriginalPrice = 10, DiscountedPrice = 5, Quantity = 1,
            PickupFrom = DateTimeOffset.UtcNow, PickupUntil = DateTimeOffset.UtcNow.AddHours(2)
        }, null);

        Assert.Equal(ErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public async Task MealWithOrder_CannotBeWithdrawn_MealWithoutOrder_Can()
    {
        var restaurant = await _world.RestaurantUserAsync();
        var ordered = await _world.MealAsync(restaurant);
        var free = await _world.MealAsync(restaurant);
        await _world.OrderAsync(await _world.DonorAsync(), ordered);

        Assert.Equal(ErrorCodes.MealHasOrders, (await _world.Flow().Meals.WithdrawAsync(restaurant, ordered.Id)).ErrorCode);
        Assert.True((await _world.Flow().Meals.WithdrawAsync(restaurant, free.Id)).Succeeded);
        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Meals.GetAsync(free.Id)).ErrorCode);
    }

    [Fact]
    public async Task Search_ShowsOnlyAvailableMeals()
    {
        var restaurant = await _world.RestaurantUserAsync();
        var meal = await _world.MealAsync(restaurant);
        var withdrawn = await _world.MealAsync(restaurant);
        await _world.Flow().Meals.WithdrawAsync(restaurant, withdrawn.Id);

        var page = await _world.Flow().Meals.SearchAvailableAsync(new ListMealsRequest { RestaurantId = meal.RestaurantId });

        Assert.Single(page.Items);
        Assert.Equal(meal.Id, page.Items[0].Id);
    }
}
