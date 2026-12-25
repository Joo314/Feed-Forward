using FeedForward.BLL.DTOs.Reports;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-09, FR-23, FR-24 (T15 to T17) and BR-21 (no provider payout for a confirmed report).
public class ReportTests : IClassFixture<TestDatabase>
{
    private const string Reason = "الأكل موصلش للشخص المحتاج";
    private readonly FlowWorld _world;

    public ReportTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task Report_BeforeThePhotoIsVisible_IsRefused()
    {
        var provider = await _world.ProviderUserAsync();
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        await _world.DeliveredAsync(provider, orderId);

        var result = await _world.Flow().Reports.CreateAsync(donor, orderId, new CreateReportRequest { Reason = Reason });
        Assert.Equal(ErrorCodes.ReportWindowClosed, result.ErrorCode);
    }

    [Fact]
    public async Task Report_OncePerOrder_MovesItUnderReview_AndTellsTheAdmins()
    {
        var admin = await _world.AdminAsync();
        var provider = await _world.ProviderUserAsync();
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        await _world.ApprovedAsync(provider, orderId);

        var first = await _world.Flow().Reports.CreateAsync(donor, orderId, new CreateReportRequest { Reason = Reason });
        var second = await _world.Flow().Reports.CreateAsync(donor, orderId, new CreateReportRequest { Reason = Reason });

        Assert.True(first.Succeeded);
        Assert.Equal(ReportStatus.Pending, first.Data!.Status);
        Assert.Equal(ErrorCodes.ReportAlreadyExists, second.ErrorCode);
        Assert.Equal(OrderStatus.UnderReview, (await _world.LoadOrderAsync(orderId)).Status);
        using var context = _world.Services.NewContext();
        Assert.Equal(1, await context.Notifications.CountAsync(n => n.UserId == admin && n.OrderId == orderId && n.Type == NotificationType.ReportReceived));
    }

    [Fact]
    public async Task Report_ByAnotherDonor_IsNotFound()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.ApprovedAsync(provider, orderId);
        var stranger = await _world.DonorAsync();

        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Reports.CreateAsync(stranger, orderId, new CreateReportRequest { Reason = Reason })).ErrorCode);
    }

    [Fact]
    public async Task Report_After24Hours_IsRefused()
    {
        var provider = await _world.ProviderUserAsync();
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        var proofId = await _world.ApprovedAsync(provider, orderId);
        using (var context = _world.Services.NewContext())
        {
            var proof = await context.HandoverProofs.SingleAsync(p => p.Id == proofId);
            proof.ReviewedAt = proof.ReviewedAt!.Value.AddHours(-25);
            await context.SaveChangesAsync();
        }

        var result = await _world.Flow().Reports.CreateAsync(donor, orderId, new CreateReportRequest { Reason = Reason });
        Assert.Equal(ErrorCodes.ReportWindowClosed, result.ErrorCode);
    }

    [Fact]
    public async Task ConfirmedReport_RefundsTheDonor_CancelsTheProviderPayout_AndSuspends()
    {
        var provider = await _world.ProviderUserAsync();
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        await _world.ApprovedAsync(provider, orderId);
        var report = await _world.Flow().Reports.CreateAsync(donor, orderId, new CreateReportRequest { Reason = Reason });

        var decided = await _world.Flow().Reports.DecideAsync(await _world.AdminAsync(), report.Data!.Id,
            new DecideReportRequest { Status = ReportStatus.Confirmed, SuspendProvider = true });

        Assert.Equal(ReportStatus.Confirmed, decided.Data!.Status);
        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);
        Assert.Contains(_world.Gateway.Refunds, r => r.Amount == order.TotalAmount);

        using var context = _world.Services.NewContext();
        var payouts = await context.Payouts.AsNoTracking().Where(p => p.OrderId == orderId).ToListAsync();
        Assert.Equal(PayoutStatus.Cancelled, payouts.Single(p => p.PayeeType == PayeeType.DeliveryProvider && p.Amount > 0).Status);
        Assert.Equal(-order.MealsTotal, payouts.Single(p => p.PayeeType == PayeeType.DeliveryProvider && p.Amount < 0).Amount);
        Assert.Equal(PayoutStatus.Pending, payouts.Single(p => p.PayeeType == PayeeType.Restaurant).Status);
        var providerRow = await context.DeliveryProviders.AsNoTracking().SingleAsync(p => p.UserId == provider);
        Assert.Equal(ApprovalStatus.Suspended, providerRow.ApprovalStatus);
    }

    [Fact]
    public async Task RejectedReport_ReturnsTheOrderToDelivered()
    {
        var provider = await _world.ProviderUserAsync();
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        await _world.ApprovedAsync(provider, orderId);
        var report = await _world.Flow().Reports.CreateAsync(donor, orderId, new CreateReportRequest { Reason = Reason });

        var decided = await _world.Flow().Reports.DecideAsync(await _world.AdminAsync(), report.Data!.Id,
            new DecideReportRequest { Status = ReportStatus.Rejected });

        Assert.Equal(ReportStatus.Rejected, decided.Data!.Status);
        Assert.Equal(OrderStatus.Delivered, (await _world.LoadOrderAsync(orderId)).Status);
        var again = await _world.Flow().Reports.DecideAsync(await _world.AdminAsync(), report.Data.Id,
            new DecideReportRequest { Status = ReportStatus.Confirmed });
        Assert.Equal(ErrorCodes.InvalidState, again.ErrorCode);
    }
}
