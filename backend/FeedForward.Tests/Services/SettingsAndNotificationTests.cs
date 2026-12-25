using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Devices;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Validators;
using FeedForward.DAL.Entities;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-04 / FR-21 (insert-only settings) and FR-20 (read, devices, outbox).
public class SettingsAndNotificationTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public SettingsAndNotificationTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task SavingFees_AddsANewRow_OldOrdersKeepTheirSnapshot()
    {
        var admin = await _world.AdminAsync();
        var donor = await _world.DonorAsync();
        var restaurant = await _world.RestaurantUserAsync();
        var old = await _world.OrderAsync(donor, await _world.MealAsync(restaurant));

        var saved = await _world.Flow().Settings.SaveFeesAsync(admin, new FeeSettingsRequest
        {
            DeliveryPercent = 12m, PlatformPercent = 1m, GatewayPercent = 2.75m, GatewayFixed = 3m,
            MaxReassignAttempts = 3, PaymentTimeoutMin = 30, AcceptTimeoutMin = 15, PickupTimeoutMin = 30, DeliveryTimeoutMin = 60
        });

        Assert.Equal(12m, (await _world.Flow().Settings.GetFeesAsync()).DeliveryPercent);
        Assert.Equal(saved.Id, (await _world.Flow().Settings.GetFeesAsync()).Id);
        Assert.NotEqual(12m, (await _world.LoadOrderAsync(old.Id)).DeliveryPercent);
        using var context = _world.Services.NewContext();
        Assert.True(await context.FeeSettings.CountAsync() >= 2);
    }

    [Fact]
    public async Task Areas_DuplicateNameIsRefused_AndTurnedOffAreasAreHidden()
    {
        var first = (await _world.Flow().Monitoring.AddAreaAsync(Area("منطقة أولى", "First area"))).Data!;
        var second = (await _world.Flow().Monitoring.AddAreaAsync(Area("منطقة تانية", "Second area"))).Data!;

        Assert.Equal(ErrorCodes.AreaNameTaken, (await _world.Flow().Monitoring.AddAreaAsync(Area("منطقة تالتة", " First area "))).ErrorCode);
        Assert.Equal(ErrorCodes.AreaNameTaken, (await _world.Flow().Monitoring.UpdateAreaAsync(second.Id, Area("منطقة أولى", "Second area"))).ErrorCode);

        // An area may keep its own name, and once off donors no longer see it.
        var off = Area("منطقة أولى", "First area");
        off.IsActive = false;
        Assert.True((await _world.Flow().Monitoring.UpdateAreaAsync(first.Id, off)).Succeeded);
        var active = await _world.Flow().Monitoring.ListAreasAsync(new ListAreasRequest { IsActive = true, PageSize = 50 });
        Assert.DoesNotContain(active.Items, a => a.Id == first.Id);
        Assert.Contains(active.Items, a => a.Id == second.Id);
    }

    private static AreaRequest Area(string nameAr, string nameEn) => new() { NameAr = nameAr, NameEn = nameEn, Latitude = 30m, Longitude = 31m };

    [Fact]
    public void RecommendationWeights_MustSumToOne()
    {
        var request = new RecommendationSettingsRequest
        {
            SwingCost = 0.5m, SwingArea = 0.3m, SwingUrgency = 0.3m, SavingsRange = 0.5m, AreaRadiusKm = 5m, MinLeadMinutes = 30,
            MinOverlapMinutes = 15, UrgencyHorizonMinutes = 120, TieEpsilon = 0.01m, TopK = 10, MaxRestaurantsPerDonation = 3, OptimizerTimeLimitMs = 1000
        };
        var result = new RecommendationSettingsRequestValidator().Validate(request);
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.WeightsMustSumToOne);

        request.SwingUrgency = 0.2m;
        Assert.True(new RecommendationSettingsRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public async Task Notifications_MarkRead_OnlyMine()
    {
        var donor = await _world.DonorAsync();
        var other = await _world.DonorAsync();
        var flow = _world.Flow();
        flow.Notifications.Add(donor, DAL.Enums.NotificationType.DonationThanks, null);
        flow.Notifications.Add(donor, DAL.Enums.NotificationType.DonationThanks, null);
        await flow.Context.SaveChangesAsync();
        var mine = await _world.Flow().Notifications.ListMineAsync(donor, new PageRequest());

        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Notifications.MarkReadAsync(other, mine.Items[0].Id)).ErrorCode);
        Assert.True((await _world.Flow().Notifications.MarkReadAsync(donor, mine.Items[0].Id)).Succeeded);
        await _world.Flow().Notifications.MarkAllReadAsync(donor);
        Assert.All((await _world.Flow().Notifications.ListMineAsync(donor, new PageRequest())).Items, n => Assert.True(n.IsRead));
    }

    [Fact]
    public async Task DeviceToken_MovesToTheLastUser_AndOnlyTheOwnerRemovesIt()
    {
        var first = await _world.DonorAsync();
        var second = await _world.DonorAsync();
        var token = "fcm:" + Guid.NewGuid().ToString("N");

        await _world.Flow().Notifications.RegisterDeviceAsync(first, new RegisterDeviceRequest { Token = token });
        await _world.Flow().Notifications.RegisterDeviceAsync(second, new RegisterDeviceRequest { Token = token });

        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Notifications.RemoveDeviceAsync(first, token)).ErrorCode);
        using (var context = _world.Services.NewContext())
            Assert.Equal(second, (await context.DeviceTokens.AsNoTracking().SingleAsync(d => d.Token == token)).UserId);
        Assert.True((await _world.Flow().Notifications.RemoveDeviceAsync(second, token)).Succeeded);
    }

    [Fact]
    public void Outbox_SendsOnlySavedNotifications_AndDropsUnsavedOnes()
    {
        var outbox = new NotificationOutbox();
        var saved = new Notification { Id = 7 };
        var unsaved = new Notification();
        outbox.Enqueue(saved);
        outbox.Enqueue(unsaved);

        Assert.Same(saved, Assert.Single(outbox.TakeSaved(DateTimeOffset.UtcNow)));
        Assert.Empty(outbox.TakeSaved(DateTimeOffset.UtcNow.Add(NotificationOutbox.SaveGrace).AddSeconds(1)));
        unsaved.Id = 8;
        Assert.Empty(outbox.TakeSaved(DateTimeOffset.UtcNow));
    }
}
