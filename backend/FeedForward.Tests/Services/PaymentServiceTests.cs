using FeedForward.BLL.DTOs.Payments;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FeedForward.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.Tests.Services;

// FR-10.2, NFR-03 (HMAC first, each transaction once), BR-08 (refunds).
public class PaymentServiceTests : IClassFixture<TestDatabase>
{
    private readonly FlowWorld _world;

    public PaymentServiceTests(TestDatabase database) => _world = new FlowWorld(database);

    private async Task<(int Donor, int OrderId, string GatewayOrderId, decimal Total)> StartedAsync()
    {
        var donor = await _world.DonorAsync();
        var order = await _world.OrderAsync(donor, await _world.MealAsync(await _world.RestaurantUserAsync()));
        var start = await _world.Flow().Payments.StartAsync(donor, order.Id);
        Assert.True(start.Succeeded);
        return (donor, order.Id, start.Data!.PaymentUrl.Split('/').Last(), order.Breakdown.TotalAmount);
    }

    [Fact]
    public async Task Start_SendsTheOrderTotal_WithAUniqueReference()
    {
        var (_, orderId, _, total) = await StartedAsync();

        var checkout = _world.Gateway.Checkouts.Last();
        Assert.Equal(total, checkout.Amount);
        Assert.StartsWith($"pay-{orderId}-", checkout.Reference);
        Assert.InRange(checkout.ExpiresInSeconds, 60, 600);
    }

    [Fact]
    public async Task Start_WithoutPaymobKeys_Is503()
    {
        var donor = await _world.DonorAsync();
        var order = await _world.OrderAsync(donor, await _world.MealAsync(await _world.RestaurantUserAsync()));
        _world.Gateway.IsConfigured = false;
        try
        {
            Assert.Equal(ErrorCodes.ServiceUnavailable, (await _world.Flow().Payments.StartAsync(donor, order.Id)).ErrorCode);
        }
        finally
        {
            _world.Gateway.IsConfigured = true;
        }
    }

    [Fact]
    public async Task Webhook_WithBadHmac_IsRejected_AndChangesNothing()
    {
        var (_, orderId, gatewayOrderId, total) = await StartedAsync();
        var body = _world.Gateway.QueueWebhook(gatewayOrderId, total);

        var result = await _world.Flow().Payments.HandleWebhookAsync(body, "forged");

        Assert.Equal(ErrorCodes.InvalidSignature, result.ErrorCode);
        Assert.Equal(OrderStatus.PendingPayment, (await _world.LoadOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task Webhook_Success_PaysTheOrder_Once()
    {
        var (donor, orderId, gatewayOrderId, total) = await StartedAsync();
        var body = _world.Gateway.QueueWebhook(gatewayOrderId, total);

        var first = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);
        var second = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);

        Assert.Equal(WebhookOutcome.OrderPaid, first.Data);
        Assert.Equal(WebhookOutcome.DuplicateIgnored, second.Data);
        var order = await _world.LoadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.NotNull(order.PaidAt);

        using var context = _world.Services.NewContext();
        Assert.True(await context.Notifications.AnyAsync(n => n.UserId == donor && n.OrderId == orderId && n.Type == NotificationType.OrderPaid));
    }

    [Fact]
    public async Task Webhook_Failure_KeepsTheOrderWaiting()
    {
        var (_, orderId, gatewayOrderId, total) = await StartedAsync();
        var body = _world.Gateway.QueueWebhook(gatewayOrderId, total, success: false);

        var result = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);

        Assert.Equal(WebhookOutcome.PaymentFailed, result.Data);
        Assert.Equal(OrderStatus.PendingPayment, (await _world.LoadOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task Webhook_WrongAmount_DoesNotPay()
    {
        var (_, orderId, gatewayOrderId, total) = await StartedAsync();
        var body = _world.Gateway.QueueWebhook(gatewayOrderId, total - 1m);

        var result = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);

        Assert.Equal(WebhookOutcome.AmountMismatch, result.Data);
        Assert.Equal(OrderStatus.PendingPayment, (await _world.LoadOrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task Webhook_AfterCancel_RefundsThePaymentInFull()
    {
        var (donor, orderId, gatewayOrderId, total) = await StartedAsync();
        await _world.Flow().Orders.CancelAsync(donor, orderId);
        var body = _world.Gateway.QueueWebhook(gatewayOrderId, total);

        var result = await _world.Flow().Payments.HandleWebhookAsync(body, FakePaymentGateway.ValidHmac);

        Assert.Equal(WebhookOutcome.LatePaymentRefunded, result.Data);
        Assert.Contains(_world.Gateway.Refunds, r => r.Amount == total);
        Assert.Equal(OrderStatus.Cancelled, (await _world.LoadOrderAsync(orderId)).Status);

        using var context = _world.Services.NewContext();
        var payment = await context.Payments.AsNoTracking().SingleAsync(p => p.GatewayOrderId == gatewayOrderId);
        Assert.Equal(PaymentStatus.Refunded, payment.Status);
    }

    [Fact]
    public async Task Webhook_SuccessAfterADeclinedTry_PaysTheOrder()
    {
        var (_, orderId, gatewayOrderId, total) = await StartedAsync();
        var declined = _world.Gateway.QueueWebhook(gatewayOrderId, total, success: false);
        var retried = _world.Gateway.QueueWebhook(gatewayOrderId, total);

        await _world.Flow().Payments.HandleWebhookAsync(declined, FakePaymentGateway.ValidHmac);
        var result = await _world.Flow().Payments.HandleWebhookAsync(retried, FakePaymentGateway.ValidHmac);

        Assert.Equal(WebhookOutcome.OrderPaid, result.Data);
        Assert.Equal(OrderStatus.Paid, (await _world.LoadOrderAsync(orderId)).Status);
    }
}
