using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// FR-09, FR-29, BR-13, BR-15, BR-19. No area → delivery is the minimum, 20 EGP; fees 0 % platform, 2.75 % + 3 gateway.
public class RecommendationTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private readonly FlowWorld _world;

    public RecommendationTests(TestDatabase database) => _world = new FlowWorld(database);

    // Each test sees only its own meals.
    public async Task InitializeAsync()
    {
        using var context = _world.Services.NewContext();
        await context.Meals.ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MealStatus.Withdrawn));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Ai_down_sorts_by_total_and_the_offer_can_be_ordered_at_its_price()
    {
        var donor = await _world.DonorAsync();
        var dear = await MealAsync(60m, 10);
        var cheap = await MealAsync(50m, 10);

        var result = (await _world.Flow().Recommendations.RecommendAsync(donor, Ask(500m, 5))).Data!;

        Assert.True(result.IsFallback);
        Assert.Equal(new[] { cheap.RestaurantId, dear.RestaurantId }, result.Offers.Select(o => o.RestaurantId));
        // (250 + 20 + 3) / 0.9725, rounded up
        Assert.Equal(280.72m, result.Offers[0].Breakdown.TotalAmount);
        var order = await _world.Flow().Orders.PlaceAsync(donor, new PlaceOrderRequest
        {
            RestaurantId = cheap.RestaurantId,
            Items = { new OrderItemRequest { MealId = cheap.Id, Quantity = 5 } },
            ExpectedTotal = result.Offers[0].Breakdown.TotalAmount,
            RecommendationEventId = result.Offers[0].RecommendationEventId
        });
        Assert.True(order.Succeeded, order.ErrorCode);
    }

    [Fact]
    public async Task Small_budget_gives_a_partial_offer_or_the_minimum_budget()
    {
        var donor = await _world.DonorAsync();
        await MealAsync(50m, 10);

        var partial = (await _world.Flow().Recommendations.RecommendAsync(donor, Ask(200m, 5))).Data!.Offers.Single();
        Assert.True(partial.IsPartial);
        Assert.Equal(3, partial.MealsCount);
        Assert.Equal(280.72m, partial.BudgetForAllMeals);

        var none = (await _world.Flow().Recommendations.RecommendAsync(donor, Ask(30m, 5))).Data!;
        Assert.Empty(none.Offers);
        Assert.Equal(75.07m, none.MinimumBudget);   // (50 + 20 + 3) / 0.9725
    }

    [Fact]
    public async Task Ai_order_is_kept_and_an_offer_with_another_price_is_dropped()
    {
        var donor = await _world.DonorAsync();
        var dear = await MealAsync(60m, 10);
        var cheap = await MealAsync(50m, 10);
        AiOffer Offer(MealResponse m, decimal total) => new(m.RestaurantId, new[] { new AiItem(m.Id, 5) }, total, 0.123456m, null, DateTimeOffset.UtcNow, m.PickupUntil);

        AiRecommendationRequest? sent = null;
        _world.Ai.Recommend = r => { sent = r; return new("1.0.0", null, new[] { Offer(dear, 332.14m), Offer(cheap, 280.72m) }); };
        var result = (await _world.Flow().Recommendations.RecommendAsync(donor, Ask(500m, 5))).Data!;
        Assert.False(result.IsFallback);
        Assert.Equal(new[] { dear.RestaurantId, cheap.RestaurantId }, result.Offers.Select(o => o.RestaurantId));
        Assert.All(sent!.Restaurants, r => Assert.Equal(20m, r.DeliveryFee));
        using (var context = _world.Services.NewContext())
        {
            var log = await context.RecommendationRequests.Include(r => r.ModelVersion).Include(r => r.Events).SingleAsync(r => r.Id == result.RequestId);
            Assert.Equal((false, "1.0.0", 2), (log.IsFallback, log.ModelVersion!.Version, log.Events.Count));
        }

        _world.Ai.Recommend = _ => new("1.0.0", null, new[] { Offer(dear, 300m), Offer(cheap, 280.72m) });
        result = (await _world.Flow().Recommendations.RecommendAsync(donor, Ask(500m, 5))).Data!;
        Assert.Equal(cheap.RestaurantId, Assert.Single(result.Offers).RestaurantId);
    }

    [Fact]
    public async Task Plan_is_priced_again_and_a_wrong_one_falls_back()
    {
        var donor = await _world.DonorAsync();
        var a = await MealAsync(50m, 4);
        var b = await MealAsync(60m, 4);
        AiPlanResult Plan(decimal total, int quantity = 4) => new("optimize-1.0.0", null, null, total, new[]
        {
            new AiAllocation(a.RestaurantId, new[] { new AiItem(a.Id, quantity) }, DateTimeOffset.UtcNow, a.PickupUntil),
            new AiAllocation(b.RestaurantId, new[] { new AiItem(b.Id, 2) }, DateTimeOffset.UtcNow, b.PickupUntil)
        });

        // 200 + 20 and 120 + 20 = 360 → (360 + 3) / 0.9725 = 373.27: one gateway fee
        _world.Ai.Optimize = _ => Plan(373.27m);
        var plan = (await _world.Flow().Recommendations.PlanAsync(donor, Ask(500m, 6))).Data!;
        Assert.Equal((6, false, 360m, 13.27m, 373.27m, 126.73m), (plan.MealsCount, plan.IsPartial, plan.Subtotal, plan.GatewayFee, plan.TotalAmount, plan.RemainingBudget));
        Assert.Equal(plan.TotalAmount, plan.Orders.Sum(o => o.Breakdown.TotalAmount));
        Assert.Null(plan.Recommendations);

        foreach (var wrong in new[] { Plan(373.00m), Plan(373.27m, quantity: 5) })
        {
            _world.Ai.Optimize = _ => wrong;
            plan = (await _world.Flow().Recommendations.PlanAsync(donor, Ask(500m, 6))).Data!;
            Assert.Empty(plan.Orders);
            Assert.NotEmpty(plan.Recommendations!.Offers);
        }

        // Optimizer down: the other AI call is not waited for.
        _world.Ai.Optimize = null;
        var calls = _world.Ai.RecommendCalls;
        plan = (await _world.Flow().Recommendations.PlanAsync(donor, Ask(500m, 6))).Data!;
        Assert.True(plan.Recommendations!.IsFallback);
        Assert.Equal(calls, _world.Ai.RecommendCalls);
    }

    [Fact]
    public async Task Unknown_area_is_refused_and_no_meals_is_an_empty_answer()
    {
        var donor = await _world.DonorAsync();
        var unknown = Ask(500m, 5);
        unknown.AreaId = 999999;
        Assert.Equal(ErrorCodes.AreaNotAvailable, (await _world.Flow().Recommendations.RecommendAsync(donor, unknown)).ErrorCode);

        var empty = (await _world.Flow().Recommendations.PlanAsync(donor, Ask(500m, 5))).Data!;
        Assert.Empty(empty.Recommendations!.Offers);
        Assert.Null(empty.Recommendations.MinimumBudget);
    }

    private static GetRecommendationsRequest Ask(decimal budget, int meals) => new() { Budget = budget, MealsCount = meals };

    private async Task<MealResponse> MealAsync(decimal price, int quantity) => await _world.MealAsync(await _world.RestaurantUserAsync(), price, quantity);
}
