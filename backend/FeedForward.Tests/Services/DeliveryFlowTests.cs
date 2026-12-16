using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-06 (first accept wins), BR-11 (capture token), BR-14 (photo decides through ProofReviewService), FR-15 to FR-17, FR-27.2.
public class DeliveryFlowTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public DeliveryFlowTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task MarkReady_StoresARiskAssessmentPerProvider()
    {
        await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();

        using var context = _world.Services.NewContext();
        var assessments = await context.DeliveryRiskAssessments.AsNoTracking().Where(a => a.OrderId == orderId).ToListAsync();
        Assert.NotEmpty(assessments);
        Assert.All(assessments, a => Assert.Null(a.ModelVersionId));
        Assert.All(assessments, a => Assert.InRange(a.FailureProbability, 0m, 0.95m));
    }

    [Fact]
    public async Task FirstAcceptWins_SecondGetsOrderAlreadyTaken()
    {
        var first = await _world.ProviderUserAsync();
        var second = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();

        var accepted = await _world.Flow().Deliveries.AcceptAsync(first, orderId, new AcceptOrderRequest { Latitude = 30m, Longitude = 31m });
        var late = await _world.Flow().Deliveries.AcceptAsync(second, orderId, new AcceptOrderRequest());

        Assert.True(accepted.Succeeded);
        Assert.Equal(1, accepted.Data!.AttemptNo);
        Assert.Equal(OrderStatus.Assigned, accepted.Data.OrderStatus);
        Assert.Equal(ErrorCodes.OrderAlreadyTaken, late.ErrorCode);
    }

    [Fact]
    public async Task OtherRestaurant_CannotConfirmMyHandover()
    {
        var provider = await _world.ProviderUserAsync();
        var otherRestaurant = await _world.RestaurantUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.Flow().Deliveries.AcceptAsync(provider, orderId, new AcceptOrderRequest());

        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Deliveries.ConfirmHandoverAsync(otherRestaurant, orderId)).ErrorCode);
    }

    [Fact]
    public async Task Handover_BeforeAProviderAccepts_IsRefused()
    {
        var (_, restaurant, orderId) = await _world.ReadyOrderAsync();

        Assert.Equal(ErrorCodes.InvalidState, (await _world.Flow().Deliveries.ConfirmHandoverAsync(restaurant, orderId)).ErrorCode);
    }

    [Fact]
    public async Task Proof_NeedsAValidOneTimeToken()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var deliveryId = await _world.PickedUpAsync(provider, orderId);

        var noToken = await _world.Flow().Deliveries.UploadProofAsync(provider, deliveryId, new UploadProofRequest { CaptureToken = "guess" }, FakeFileStorage.Jpeg());
        Assert.Equal(ErrorCodes.CaptureTokenInvalid, noToken.ErrorCode);

        var token = await _world.Flow().Deliveries.IssueCaptureTokenAsync(provider, deliveryId);
        var uploaded = await _world.Flow().Deliveries.UploadProofAsync(provider, deliveryId,
            new UploadProofRequest { CaptureToken = token.Data!.CaptureToken }, FakeFileStorage.Jpeg());

        Assert.True(uploaded.Succeeded);
        Assert.Equal(ProofStatus.NeedsReview, uploaded.Data!.Status);
        Assert.Equal(OrderStatus.Delivered, uploaded.Data.OrderStatus);

        // Used once: the delivery is over and the token is gone.
        var reused = await _world.Flow().Deliveries.UploadProofAsync(provider, deliveryId,
            new UploadProofRequest { CaptureToken = token.Data.CaptureToken }, FakeFileStorage.Jpeg());
        Assert.Equal(ErrorCodes.InvalidState, reused.ErrorCode);
    }

    [Fact]
    public async Task ExpiredCaptureToken_IsRejected()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var deliveryId = await _world.PickedUpAsync(provider, orderId);
        var token = await _world.Flow().Deliveries.IssueCaptureTokenAsync(provider, deliveryId);

        using (var context = _world.Services.NewContext())
        {
            var delivery = await context.Deliveries.SingleAsync(d => d.Id == deliveryId);
            delivery.CaptureTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await context.SaveChangesAsync();
        }

        var result = await _world.Flow().Deliveries.UploadProofAsync(provider, deliveryId,
            new UploadProofRequest { CaptureToken = token.Data!.CaptureToken }, FakeFileStorage.Jpeg());
        Assert.Equal(ErrorCodes.CaptureTokenExpired, result.ErrorCode);
    }

    [Fact]
    public async Task HiddenPhoto_ShownToDonor_OnlyAfterAdminApproves()
    {
        var provider = await _world.ProviderUserAsync();
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        var proofId = await DeliverAsync(provider, orderId);

        Assert.Equal(ErrorCodes.NotFound, (await _world.Flow().Proofs.GetVisibleImageAsync(donor, UserRole.Donor, orderId)).ErrorCode);

        var admin = await _world.AdminAsync();
        var reviewed = await _world.Flow().Proofs.ReviewAsync(admin, proofId, new ReviewProofRequest { Status = ProofStatus.ApprovedByAdmin });
        Assert.Equal(ProofStatus.ApprovedByAdmin, reviewed.Data!.Status);

        var image = await _world.Flow().Proofs.GetVisibleImageAsync(donor, UserRole.Donor, orderId);
        Assert.StartsWith("https://img.test/signed/", image.Data!.ImageUrl);
        Assert.Equal(OrderStatus.Delivered, (await _world.LoadOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task RejectedPhoto_FailsTheOrder_AndRefundsEverything()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var proofId = await DeliverAsync(provider, orderId);

        var reviewed = await _world.Flow().Proofs.ReviewAsync(await _world.AdminAsync(), proofId,
            new ReviewProofRequest { Status = ProofStatus.RejectedByAdmin });

        Assert.Equal(ProofStatus.RejectedByAdmin, reviewed.Data!.Status);
        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);
        Assert.Contains(_world.Gateway.Refunds, r => r.Amount == order.TotalAmount);
        Assert.Equal(DeliveryStatus.Failed, order.Deliveries.Single().Status);
    }

    private async Task<int> DeliverAsync(int provider, int orderId)
    {
        var deliveryId = await _world.PickedUpAsync(provider, orderId);
        var token = await _world.Flow().Deliveries.IssueCaptureTokenAsync(provider, deliveryId);
        var uploaded = await _world.Flow().Deliveries.UploadProofAsync(provider, deliveryId,
            new UploadProofRequest { CaptureToken = token.Data!.CaptureToken }, FakeFileStorage.Jpeg());
        return uploaded.Data!.Id;
    }
}
