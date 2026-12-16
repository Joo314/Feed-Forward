using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Services;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Payouts;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// BR-21: restaurant money held from the payment and payable at the restaurant's handover; provider paid after the photo
// is accepted (and the 24 h report window); a failed delivery after pickup is a provider debt; manual settlement.
public class PayoutTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public PayoutTests(TestDatabase database) => _world = new FlowWorld(database);

    private async Task<List<Payout>> PayoutsOfAsync(int orderId)
    {
        using var context = _world.Services.NewContext();
        return await context.Payouts.AsNoTracking().Where(p => p.OrderId == orderId).OrderBy(p => p.Id).ToListAsync();
    }

    private async Task WalletAsync(int userId, string wallet) =>
        Assert.True((await _world.Flow().Payouts.UpdateWalletAsync(userId,
            new UpdatePayoutWalletRequest { WalletNumber = wallet, Issuer = WalletIssuer.Vodafone })).Succeeded);

    [Fact]
    public async Task Pickup_CreatesTheRestaurantPayoutOnce()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.PickedUpAsync(provider, orderId);

        var order = await _world.LoadOrderAsync(orderId);
        var flow = _world.Flow();
        await flow.Payouts.AddRestaurantPayoutAsync(order, DateTimeOffset.UtcNow);
        await flow.Context.SaveChangesAsync();

        var payout = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(PayeeType.Restaurant, payout.PayeeType);
        Assert.Equal(order.MealsTotal, payout.Amount);
        Assert.Equal(PayoutService.RestaurantKey(orderId), payout.IdempotencyKey);
        Assert.Equal(PayoutStatus.Pending, payout.Status);
    }

    [Fact]
    public async Task ApprovedPhoto_PaysTheProvider_OnlyAfterTheReportWindow()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, restaurant, orderId) = await _world.ReadyOrderAsync();
        await WalletAsync(restaurant, "01011111111");
        await WalletAsync(provider, "01022222222");
        await _world.ApprovedAsync(provider, orderId);

        var now = DateTimeOffset.UtcNow;
        await _world.Flow().Payouts.SendDueAsync(now, CancellationToken.None);
        var payouts = await PayoutsOfAsync(orderId);
        Assert.Equal(PayoutStatus.Sent, payouts.Single(p => p.PayeeType == PayeeType.Restaurant).Status);
        var providerPayout = payouts.Single(p => p.PayeeType == PayeeType.DeliveryProvider);
        Assert.Equal(PayoutStatus.Pending, providerPayout.Status);
        Assert.Equal((await _world.LoadOrderAsync(orderId)).DeliveryShare, providerPayout.Amount);

        await _world.Flow().Payouts.SendDueAsync(now.AddHours(25), CancellationToken.None);
        providerPayout = (await PayoutsOfAsync(orderId)).Single(p => p.PayeeType == PayeeType.DeliveryProvider);
        Assert.Equal(PayoutStatus.Sent, providerPayout.Status);
        Assert.Equal("01022222222", providerPayout.WalletNumber);
        Assert.Single(_world.Payouts.Sent, s => s.Reference == providerPayout.IdempotencyKey);
    }

    [Fact]
    public async Task RejectedPhoto_ProviderOwesTheMeals_RestaurantKeepsItsPayout_DonorIsRefunded()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var proofId = await _world.DeliveredAsync(provider, orderId);

        await _world.Flow().Proofs.ReviewAsync(await _world.AdminAsync(), proofId, new ReviewProofRequest { Status = ProofStatus.RejectedByAdmin });

        var order = await _world.LoadOrderAsync(orderId);
        var payouts = await PayoutsOfAsync(orderId);
        Assert.Equal(PayoutStatus.Pending, payouts.Single(p => p.PayeeType == PayeeType.Restaurant).Status);
        var debt = payouts.Single(p => p.PayeeType == PayeeType.DeliveryProvider);
        Assert.Equal(-order.MealsTotal, debt.Amount);
        Assert.Equal(PayoutService.PenaltyKey(order.Deliveries.Single().Id), debt.IdempotencyKey);
        Assert.Equal(OrderStatus.Refunded, order.Status);
    }

    [Fact]
    public async Task DonorPayment_HoldsTheRestaurantMoney_TheRestaurantsHandoverReleasesIt()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, restaurant, orderId) = await _world.ReadyOrderAsync();

        var held = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(PayoutStatus.OnHold, held.Status);
        Assert.Equal((await _world.LoadOrderAsync(orderId)).MealsTotal, held.Amount);
        var earnings = await _world.Flow().Payouts.GetRestaurantPayoutsAsync(restaurant, new FeedForward.BLL.DTOs.Common.PageRequest());
        Assert.Equal(held.Amount, earnings.OnHoldTotal);

        await _world.PickedUpAsync(provider, orderId);

        var released = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(held.Id, released.Id);
        Assert.Equal(PayoutStatus.Pending, released.Status);
    }

    [Fact]
    public async Task OrderFailing_BeforeHandover_CancelsTheHeldMoney_AndRefundsTheDonor()
    {
        var (_, _, orderId) = await _world.ReadyOrderAsync();

        var now = DateTimeOffset.UtcNow;
        for (var round = 1; round <= 6 && (await _world.LoadOrderAsync(orderId)).Status != OrderStatus.Refunded; round++)
            await _world.Flow().Timers.RunAsync(now.AddMinutes(16 * round));

        Assert.Equal(OrderStatus.Refunded, (await _world.LoadOrderAsync(orderId)).Status);
        var payout = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(PayoutStatus.Cancelled, payout.Status);
    }

    [Fact]
    public async Task ProviderWithADebt_CannotAccept_UntilTheAdminRecordsTheRepayment()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var proofId = await _world.DeliveredAsync(provider, orderId);
        await _world.Flow().Proofs.ReviewAsync(await _world.AdminAsync(), proofId, new ReviewProofRequest { Status = ProofStatus.RejectedByAdmin });

        var (_, _, nextOrderId) = await _world.ReadyOrderAsync();
        var refused = await _world.Flow().Deliveries.AcceptAsync(provider, nextOrderId, new FeedForward.BLL.DTOs.Deliveries.AcceptOrderRequest());
        Assert.Equal(FeedForward.BLL.Errors.ErrorCodes.ProviderHasDebt, refused.ErrorCode);

        var providerId = (await _world.LoadOrderAsync(orderId)).Deliveries.Single().ProviderId;
        var settled = await _world.Flow().Payouts.SettleAsync(new SettlePayeeRequest
        {
            PayeeType = PayeeType.DeliveryProvider, PayeeId = providerId, TransferRef = "IPN-12345"
        });
        Assert.True(settled.Succeeded);
        Assert.True(settled.Data!.Amount < 0);

        var accepted = await _world.Flow().Deliveries.AcceptAsync(provider, nextOrderId, new FeedForward.BLL.DTOs.Deliveries.AcceptOrderRequest());
        Assert.True(accepted.Succeeded);
    }

    [Fact]
    public async Task OverturnedRejection_CancelsTheDebt_AndPaysTheDelivery()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        var proofId = await _world.DeliveredAsync(provider, orderId);
        var admin = await _world.AdminAsync();
        await _world.Flow().Proofs.ReviewAsync(admin, proofId, new ReviewProofRequest { Status = ProofStatus.RejectedByAdmin });

        var overturned = await _world.Flow().Proofs.OverturnRejectionAsync(admin, proofId);

        Assert.Equal(ProofStatus.ApprovedByAdmin, overturned.Data!.Status);
        var providerPayouts = (await PayoutsOfAsync(orderId)).Where(p => p.PayeeType == PayeeType.DeliveryProvider).ToList();
        Assert.Equal(PayoutStatus.Cancelled, providerPayouts.Single(p => p.Amount < 0).Status);
        var earned = providerPayouts.Single(p => p.Amount > 0);
        Assert.Equal(PayoutStatus.Pending, earned.Status);
        Assert.Equal((await _world.LoadOrderAsync(orderId)).DeliveryPoints, earned.Points);
    }

    [Fact]
    public async Task ManualSettlement_SendsEveryDuePayout_WithTheTransferReference()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, restaurant, orderId) = await _world.ReadyOrderAsync();
        await _world.PickedUpAsync(provider, orderId);
        var restaurantId = (await _world.LoadOrderAsync(orderId)).RestaurantId;

        var balances = await _world.Flow().Payouts.GetDueBalancesAsync();
        var balance = balances.Single(b => b.PayeeType == PayeeType.Restaurant && b.PayeeId == restaurantId);

        var settled = await _world.Flow().Payouts.SettleAsync(new SettlePayeeRequest
        {
            PayeeType = PayeeType.Restaurant, PayeeId = restaurantId, TransferRef = "IPN-777"
        });

        Assert.Equal(balance.Amount, settled.Data!.Amount);
        var payout = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(PayoutStatus.Sent, payout.Status);
        Assert.Equal("MANUAL:IPN-777", payout.GatewayRef);
        Assert.Equal(FeedForward.BLL.Errors.ErrorCodes.InvalidState, (await _world.Flow().Payouts.SettleAsync(new SettlePayeeRequest
        {
            PayeeType = PayeeType.Restaurant, PayeeId = restaurantId, TransferRef = "IPN-778"
        })).ErrorCode);
    }

    [Fact]
    public async Task NoWallet_StaysPending_WithoutSending()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, _, orderId) = await _world.ReadyOrderAsync();
        await _world.PickedUpAsync(provider, orderId);

        await _world.Flow().Payouts.SendDueAsync(DateTimeOffset.UtcNow, CancellationToken.None);

        var payout = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(PayoutStatus.Pending, payout.Status);
        Assert.Equal("NO_WALLET", payout.LastError);
        Assert.DoesNotContain(_world.Payouts.Sent, s => s.Reference == payout.IdempotencyKey);
    }

    [Fact]
    public async Task GatewayFailures_AreRetried_ThenTheAdminSeesAFailedPayout_AndCanRetry()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, restaurant, orderId) = await _world.ReadyOrderAsync();
        await WalletAsync(restaurant, "01033333333");
        await _world.PickedUpAsync(provider, orderId);

        _world.Payouts.NextState = PayoutTransferState.Failed;
        try
        {
            var at = DateTimeOffset.UtcNow;
            for (var i = 0; i < PayoutService.MaxAttempts; i++)
            {
                at = at.AddHours(2);
                await _world.Flow().Payouts.SendDueAsync(at, CancellationToken.None);
            }
        }
        finally
        {
            _world.Payouts.NextState = PayoutTransferState.Sent;
        }

        var payout = Assert.Single(await PayoutsOfAsync(orderId));
        Assert.Equal(PayoutStatus.Failed, payout.Status);
        Assert.Equal(PayoutService.MaxAttempts, payout.Attempts);

        var retried = await _world.Flow().Payouts.RetryAsync(payout.Id);
        Assert.Equal(PayoutStatus.Pending, retried.Data!.Status);
        await _world.Flow().Payouts.SendDueAsync(DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None);
        Assert.Equal(PayoutStatus.Sent, Assert.Single(await PayoutsOfAsync(orderId)).Status);
    }

    [Fact]
    public async Task GatewayNotConfigured_NothingIsSent()
    {
        var provider = await _world.ProviderUserAsync();
        var (_, restaurant, orderId) = await _world.ReadyOrderAsync();
        await WalletAsync(restaurant, "01044444444");
        await _world.PickedUpAsync(provider, orderId);

        _world.Payouts.IsConfigured = false;
        try
        {
            Assert.Equal(0, await _world.Flow().Payouts.SendDueAsync(DateTimeOffset.UtcNow, CancellationToken.None));
        }
        finally
        {
            _world.Payouts.IsConfigured = true;
        }
        Assert.Equal(PayoutStatus.Pending, Assert.Single(await PayoutsOfAsync(orderId)).Status);
    }
}
