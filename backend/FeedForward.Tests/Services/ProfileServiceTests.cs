using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;

namespace FeedForward.Tests.Services;

// FR-04.1, FR-04.2: own profile only.
public class ProfileServiceTests : IClassFixture<TestDatabase>
{
    private readonly TestServices _services;

    public ProfileServiceTests(TestDatabase database) => _services = new TestServices(database);

    [Fact]
    public async Task Restaurant_UpdatesOwnProfile_WhilePending()
    {
        var request = TestData.Restaurant();
        var userId = await _services.RegisterVerifiedAsync(request);

        var updated = await _services.Restaurants().UpdateMineAsync(userId, new UpdateRestaurantRequest
        {
            Name = "مطعم جديد", Address = "شارع التحرير الدقي", Latitude = 30.0384m, Longitude = 31.2120m
        });

        Assert.True(updated.Succeeded);
        var mine = await _services.Restaurants().GetMineAsync(userId);
        Assert.Equal("مطعم جديد", mine.Data!.Name);
        Assert.Equal(30.0384m, mine.Data.Latitude);
        Assert.Equal(request.Phone, mine.Data.Phone);
        Assert.Equal(ApprovalStatus.Pending, mine.Data.ApprovalStatus);
    }

    [Fact]
    public async Task Donor_HasNoRestaurantProfile()
    {
        var userId = await _services.RegisterVerifiedAsync(TestData.Donor());

        var result = await _services.Restaurants().GetMineAsync(userId);

        Assert.Equal(ErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public async Task Provider_UpdatesVehicleAndConsent()
    {
        var userId = await _services.RegisterVerifiedAsync(TestData.Provider());

        var updated = await _services.Providers().UpdateMineAsync(userId, new UpdateDeliveryProviderRequest
        {
            VehicleType = VehicleType.Bicycle, LocationConsent = false
        });

        Assert.True(updated.Succeeded);
        Assert.Equal(VehicleType.Bicycle, updated.Data!.VehicleType);
        Assert.False(updated.Data.LocationConsent);
    }
}
