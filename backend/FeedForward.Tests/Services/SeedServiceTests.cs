using FeedForward.BLL.DTOs.Settings;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// S2: the seed runs once (idempotent).
public class SeedServiceTests : IClassFixture<TestDatabase>
{
    private readonly TestServices _services;

    public SeedServiceTests(TestDatabase database) => _services = new TestServices(database);

    [Fact]
    public async Task Seed_RunTwice_AddsEverythingOnce()
    {
        var admin = new SeedAdminSettings { Name = "Seed Admin", Email = "Seed.Admin@Test.com", Phone = "01099999999", Password = "admin1234" };

        await using (var context = _services.NewContext())
            await _services.Seed(context, admin).SeedAsync();
        await using (var context = _services.NewContext())
            await _services.Seed(context, admin).SeedAsync();

        await using var check = _services.NewContext();
        Assert.Equal(1, await check.Users.CountAsync(u => u.Role == UserRole.Admin && u.Email == "seed.admin@test.com" && u.IsPhoneVerified));
        var fee = await check.FeeSettings.SingleAsync();
        Assert.Equal(10.00m, fee.DeliveryPercent);
        Assert.Equal(2.7500m, fee.GatewayPercent);
        Assert.Equal(3.00m, fee.GatewayFixed);
        Assert.Null(fee.CreatedByAdminId);
        var rec = await check.RecommendationSettings.SingleAsync();
        Assert.Equal(1.000m, rec.SwingCost + rec.SwingArea + rec.SwingUrgency);
        Assert.Equal(2000, rec.OptimizerTimeLimitMs);
        Assert.Equal(16, await check.Areas.CountAsync());
        Assert.Equal(Enum.GetValues<ModelType>().Length, await check.ModelVersions.CountAsync());
    }
}
