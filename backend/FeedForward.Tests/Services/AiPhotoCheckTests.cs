using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-14, FR-27.1: what the AI photo check does to the attempt, the order and the payout.
public class AiPhotoCheckTests : IClassFixture<TestDatabase>
{
    private const string Hash = "00000000000000a1";
    private readonly FlowWorld _world;

    public AiPhotoCheckTests(TestDatabase database) => _world = new FlowWorld(database);

    [Fact]
    public async Task With_auto_accept_on_an_accepted_photo_pays_the_provider_without_the_admin()
    {
        _world.ProofSettings.AutoAccept = true;
        var (donor, _, orderId) = await _world.ReadyOrderAsync();
        var provider = await _world.ProviderUserAsync();
        var deliveryId = await _world.PickedUpAsync(provider, orderId);
        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Accept, Hash));

        var proof = await UploadAsync(provider, deliveryId);

        Assert.Equal(ProofStatus.Accepted, proof.Status);
        Assert.Equal(OrderStatus.Delivered, proof.OrderStatus);
        Assert.True((await _world.Flow().Proofs.GetVisibleImageAsync(donor, UserRole.Donor, orderId)).Succeeded);
        using var context = _world.Services.NewContext();
        Assert.True(await context.Payouts.AnyAsync(p => p.DeliveryId == deliveryId));
        Assert.False(await context.Notifications.AnyAsync(n => n.OrderId == orderId && n.Type == NotificationType.PhotoNeedsReview));
        var check = await context.ProofChecks.Include(c => c.ModelVersion).SingleAsync(c => c.ProofId == proof.Id);
        Assert.Equal(("proof-test", "test://proof", Hash), (check.ModelVersion!.Version, check.ModelVersion.ArtifactUri, check.PerceptualHash));
    }

    [Fact]
    public async Task By_default_an_accepted_photo_waits_for_the_admin_with_the_ai_opinion()
    {
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var provider = await _world.ProviderUserAsync();
        var deliveryId = await _world.PickedUpAsync(provider, orderId);
        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Accept, Hash));

        var proof = await UploadAsync(provider, deliveryId);

        Assert.Equal((ProofStatus.NeedsReview, OrderStatus.Delivered), (proof.Status, proof.OrderStatus));
        Assert.Equal(ProofCheckStatus.Accept, (await _world.Flow().Proofs.GetForAdminAsync(proof.Id)).Data!.AiDecision);
        using var context = _world.Services.NewContext();
        Assert.False(await context.Payouts.AnyAsync(p => p.DeliveryId == deliveryId));
        // The donor hears "delivered" once, after the approval.
        Task<int> DeliveredAsync() => context.Notifications.CountAsync(n => n.OrderId == orderId && n.Type == NotificationType.OrderDelivered);
        Assert.Equal(0, await DeliveredAsync());
        await _world.Flow().Proofs.ReviewAsync(await _world.AdminAsync(), proof.Id, new ReviewProofRequest { Status = ProofStatus.ApprovedByAdmin });
        Assert.True(await context.Payouts.AnyAsync(p => p.DeliveryId == deliveryId));
        Assert.Equal(1, await DeliveredAsync());
    }

    [Fact]
    public async Task Retake_keeps_the_order_picked_up_and_never_stores_a_face()
    {
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var provider = await _world.ProviderUserAsync();
        var deliveryId = await _world.PickedUpAsync(provider, orderId);
        var stored = _world.Storage.PrivateUploads.Count;

        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Retake, Hash, AiProofReasons.Face));
        var face = await UploadAsync(provider, deliveryId);
        Assert.Equal((ProofStatus.Retake, OrderStatus.PickedUp, 2), (face.Status, face.OrderStatus, face.AttemptsLeft));
        Assert.Equal(new[] { AiProofReasons.Face }, face.Reasons);
        Assert.Equal(stored, _world.Storage.PrivateUploads.Count);
        Assert.Null((await _world.Flow().Proofs.GetForAdminAsync(face.Id)).Data!.ImageUrl);

        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Retake, Hash, AiProofReasons.NoPackage));
        await UploadAsync(provider, deliveryId);
        Assert.Equal(stored + 1, _world.Storage.PrivateUploads.Count);

        // The third doubtful attempt goes to the admin, with its photo even if a face shows.
        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Retake, Hash, AiProofReasons.Face));
        var third = await UploadAsync(provider, deliveryId);
        Assert.Equal((ProofStatus.NeedsReview, OrderStatus.Delivered), (third.Status, third.OrderStatus));
        Assert.NotNull((await _world.Flow().Proofs.GetForAdminAsync(third.Id)).Data!.ImageUrl);
    }

    [Fact]
    public async Task Review_and_no_answer_wait_for_the_admin_without_a_payout()
    {
        foreach (var answer in new[] { FakeAi.Proof(ProofCheckStatus.Review, Hash, AiProofReasons.DoubtfulBrand), null })
        {
            var (_, _, orderId) = await _world.ReadyOrderAsync();
            var provider = await _world.ProviderUserAsync();
            var deliveryId = await _world.PickedUpAsync(provider, orderId);
            if (answer != null)
                _world.Ai.Proofs.Enqueue(answer);

            var proof = await UploadAsync(provider, deliveryId);

            Assert.Equal((ProofStatus.NeedsReview, OrderStatus.Delivered), (proof.Status, proof.OrderStatus));
            using var context = _world.Services.NewContext();
            Assert.False(await context.Payouts.AnyAsync(p => p.DeliveryId == deliveryId));
            Assert.Equal(answer == null ? 0 : 1, await context.ProofChecks.CountAsync(c => c.ProofId == proof.Id));
        }
    }

    [Fact]
    public async Task Prior_hashes_are_earlier_deliveries_only()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, first) = await _world.ReadyOrderAsync();
        var firstDelivery = await _world.PickedUpAsync(provider, first);
        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Retake, "00000000000000b1", AiProofReasons.LowQuality));
        _world.Ai.Proofs.Enqueue(FakeAi.Proof(ProofCheckStatus.Accept, "00000000000000b2"));
        await UploadAsync(provider, firstDelivery);
        await UploadAsync(provider, firstDelivery);
        Assert.DoesNotContain("00000000000000b1", _world.Ai.PriorHashes[^1]);

        var (_, _, second) = await _world.ReadyOrderAsync();
        await UploadAsync(provider, await _world.PickedUpAsync(provider, second));
        Assert.Contains("00000000000000b1", _world.Ai.PriorHashes[^1]);
        Assert.Contains("00000000000000b2", _world.Ai.PriorHashes[^1]);
    }

    private async Task<ProofResponse> UploadAsync(int provider, int deliveryId)
    {
        var token = await _world.Flow().Deliveries.IssueCaptureTokenAsync(provider, deliveryId);
        var result = await _world.Flow().Deliveries.UploadProofAsync(provider, deliveryId,
            new UploadProofRequest { CaptureToken = token.Data!.CaptureToken }, FakeFileStorage.Jpeg());
        Assert.True(result.Succeeded, result.ErrorCode);
        return result.Data!;
    }
}
