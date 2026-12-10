using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;

namespace FeedForward.Tests.Services;

// BR-06 offer waves: the first FirstWaveMinutes go to the FirstWaveSize lowest-risk providers (one new provider at least),
// then everyone. Its own class, so the number of providers in the database is known.
public class OfferWaveTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public OfferWaveTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task FirstWave_IsFiveProviders_ThenEveryone()
    {
        var providers = new List<int>();
        for (var i = 0; i < 7; i++)
            providers.Add(await _world.ProviderUserAsync());

        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var order = await _world.OrderAsync(donor, await _world.MealAsync(restaurant));
        await _world.PayAsync(donor, order.Id);
        Assert.True((await _world.Flow().Orders.MarkReadyAsync(restaurant, order.Id)).Succeeded);

        var flow = _world.Flow();
        var now = DateTimeOffset.UtcNow;
        var providerIds = flow.Context.DeliveryProviders.Where(p => providers.Contains(p.UserId)).Select(p => p.Id).ToList();

        var seeNow = 0;
        foreach (var id in providerIds)
            if ((await flow.Offers.GetOffersForAsync(id, now)).Any(o => o.OrderId == order.Id))
                seeNow++;
        Assert.Equal(5, seeNow);

        foreach (var id in providerIds)
            Assert.Contains(await flow.Offers.GetOffersForAsync(id, now.AddMinutes(4)), o => o.OrderId == order.Id);

        // Only the first wave was notified.
        Assert.Equal(5, flow.Context.Notifications.Count(n => n.OrderId == order.Id && n.Type == NotificationType.OrderReady));
    }
}
