using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Payments;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Payments;
using FeedForward.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// FR-10.2, BR-08, NFR-03. A payment is confirmed only by the verified webhook. Every payment and refund carries an
// IdempotencyKey. A payment that arrives for an order that is no longer waiting (cancelled, or already paid by another
// payment) is refunded in full right away.
public class PaymentService : IPaymentService
{
    private const int MinimumSecondsToPay = 60;
    // Refusals from Paymob before the timer stops retrying a refund and asks an administrator.
    public const int MaxRefundRefusals = 5;
    // Wait after a refund got no answer (network error, timeout, 5xx) before the timer tries again.
    public static readonly TimeSpan OutageRetryDelay = TimeSpan.FromMinutes(15);

    private readonly IPaymentRepository _paymentRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IOrderService _orderService;
    private readonly INotificationService _notificationService;
    private readonly ILedgerService _ledgerService;
    private readonly IPayoutService _payoutService;
    private readonly IPaymentGateway _gateway;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IPaymentRepository paymentRepository,
        IOrderRepository orderRepository,
        ISettingsRepository settingsRepository,
        IOrderService orderService,
        INotificationService notificationService,
        ILedgerService ledgerService,
        IPayoutService payoutService,
        IPaymentGateway gateway,
        ILogger<PaymentService> logger)
    {
        _paymentRepository = paymentRepository;
        _orderRepository = orderRepository;
        _settingsRepository = settingsRepository;
        _orderService = orderService;
        _notificationService = notificationService;
        _ledgerService = ledgerService;
        _payoutService = payoutService;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<ServiceResult<PaymentStartResponse>> StartAsync(int donorId, int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null || order.DonorId != donorId || order.Donor == null)
            return ServiceResult<PaymentStartResponse>.NotFound();
        // One order of a split donation is paid with the donation.
        if (order.Status != OrderStatus.PendingPayment || order.DonationId.HasValue)
            return ServiceResult<PaymentStartResponse>.Conflict(ErrorCodes.InvalidState);

        return await OpenCheckoutAsync(new Payment { OrderId = order.Id, Amount = order.TotalAmount, GatewayFee = order.GatewayFee },
            order.Donor, $"pay-{order.Id}-{Guid.NewGuid():N}", $"Feed Forward order {order.Id}", order.StatusChangedAt);
    }

    public async Task<ServiceResult<PaymentStartResponse>> StartDonationAsync(int donorId, int donationId)
    {
        var donation = await _orderRepository.GetDonationAsync(donationId);
        if (donation == null || donation.DonorId != donorId)
            return ServiceResult<PaymentStartResponse>.NotFound();
        if (donation.Orders.Any(o => o.Status != OrderStatus.PendingPayment))
            return ServiceResult<PaymentStartResponse>.Conflict(ErrorCodes.InvalidState);

        return await OpenCheckoutAsync(new Payment { DonationId = donation.Id, Amount = donation.Total, GatewayFee = donation.GatewayFee },
            donation.Donor, $"pay-dn-{donation.Id}-{Guid.NewGuid():N}", $"Feed Forward donation {donation.Id}", donation.CreatedAt);
    }

    // The payment page closes with the reservation (BR-05), which starts at reservedAt.
    private async Task<ServiceResult<PaymentStartResponse>> OpenCheckoutAsync(Payment payment, User donor, string key, string description, DateTimeOffset reservedAt)
    {
        var now = DateTimeOffset.UtcNow;
        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var expiresAt = reservedAt.AddMinutes(fees.PaymentTimeoutMin);
        var secondsLeft = (int)(expiresAt - now).TotalSeconds;
        if (secondsLeft < MinimumSecondsToPay)
            return ServiceResult<PaymentStartResponse>.Conflict(ErrorCodes.PaymentWindowClosed);
        if (!_gateway.IsConfigured)
            return ServiceResult<PaymentStartResponse>.Unavailable();

        GatewayCheckout checkout;
        try
        {
            checkout = await _gateway.CreateCheckoutAsync(new GatewayCheckoutRequest(
                payment.Amount, key, description, donor.Name, donor.Email, donor.Phone, secondsLeft));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Payment page could not be created for {Payment}.", description);
            return ServiceResult<PaymentStartResponse>.Unavailable();
        }

        payment.Status = PaymentStatus.Pending;
        payment.GatewayOrderId = checkout.GatewayOrderId;
        payment.IdempotencyKey = key;
        payment.CreatedAt = now;
        _paymentRepository.Add(payment);
        await _paymentRepository.SaveChangesAsync();

        return ServiceResult<PaymentStartResponse>.Success(new PaymentStartResponse { PaymentUrl = checkout.PaymentUrl, ExpiresAt = expiresAt });
    }

    public async Task<ServiceResult<WebhookOutcome>> HandleWebhookAsync(string body, string? hmac)
    {
        var transaction = _gateway.ReadWebhook(body, hmac);
        if (transaction == null)
            return ServiceResult<WebhookOutcome>.Unauthorized(ErrorCodes.InvalidSignature);

        if (transaction.IsRefundOrVoid || transaction.Pending)
            return ServiceResult<WebhookOutcome>.Success(WebhookOutcome.IgnoredNotPayment);
        if (await _paymentRepository.TransactionRefExistsAsync(transaction.TransactionId))
            return ServiceResult<WebhookOutcome>.Success(WebhookOutcome.DuplicateIgnored);

        var payment = await _paymentRepository.GetByGatewayOrderIdAsync(transaction.GatewayOrderId);
        if (payment == null && !string.IsNullOrEmpty(transaction.MerchantReference))
            payment = await _paymentRepository.GetByIdempotencyKeyAsync(transaction.MerchantReference);
        if (payment == null)
        {
            _logger.LogWarning("Webhook for an unknown payment, gateway order {GatewayOrderId}.", transaction.GatewayOrderId);
            return ServiceResult<WebhookOutcome>.Success(WebhookOutcome.UnknownPayment);
        }
        // A declined card does not end the payment page: the donor may press "Try again" and pay on the same payment.
        if (payment.Status is not (PaymentStatus.Pending or PaymentStatus.Failed))
            return ServiceResult<WebhookOutcome>.Success(WebhookOutcome.DuplicateIgnored);

        var now = DateTimeOffset.UtcNow;
        payment.TransactionRef = transaction.TransactionId;

        if (!transaction.Success)
        {
            // The order stays PendingPayment: the donor may try again until the reservation ends.
            payment.Status = PaymentStatus.Failed;
            if (payment.RestaurantDonationId.HasValue)
                (await _paymentRepository.GetRestaurantDonationAsync(payment.RestaurantDonationId.Value))!.Status = PaymentStatus.Failed;
            return await SaveOnceAsync(WebhookOutcome.PaymentFailed);
        }

        if (transaction.AmountCents != ToCents(payment.Amount))
        {
            _logger.LogError("Webhook amount {Amount} does not match payment {PaymentId}.", transaction.AmountCents, payment.Id);
            payment.TransactionRef = null;
            return ServiceResult<WebhookOutcome>.Success(WebhookOutcome.AmountMismatch);
        }

        payment.Status = PaymentStatus.Succeeded;
        payment.PaidAt = now;

        // BR-16: a donation to a restaurant fills its delivery fund and meal credit; the donor tracks nothing more.
        if (payment.RestaurantDonationId.HasValue)
        {
            var donation = (await _paymentRepository.GetRestaurantDonationAsync(payment.RestaurantDonationId.Value))!;
            donation.Status = PaymentStatus.Succeeded;
            await _ledgerService.AddDonationAsync(donation, now);
            _notificationService.Add(donation.DonorId, NotificationType.DonationThanks, null);
            return await SaveOnceAsync(WebhookOutcome.DonationPaid);
        }

        // One order, or every order of a split donation: all of them are paid, or the whole payment goes back.
        var orders = payment.DonationId.HasValue
            ? (await _orderRepository.GetDonationAsync(payment.DonationId.Value))!.Orders.OrderBy(o => o.Id).ToList()
            : new List<Order> { (await _orderRepository.GetWithDetailsAsync(payment.OrderId!.Value))! };
        if (orders.All(o => o.Status == OrderStatus.PendingPayment))
        {
            foreach (var order in orders)
            {
                _orderService.ChangeStatus(order, OrderStatus.Paid, now);
                // The restaurant's meal money is held for it now and becomes payable at pickup (BR-21).
                await _payoutService.HoldRestaurantPayoutAsync(order, now);
                if (order.DonorId.HasValue)
                    _notificationService.Add(order.DonorId.Value, NotificationType.OrderPaid, order.Id);
                _notificationService.Add(order.Restaurant.UserId, NotificationType.OrderPaid, order.Id);
            }
            return await SaveOnceAsync(payment.DonationId.HasValue ? WebhookOutcome.DonationPaid : WebhookOutcome.OrderPaid);
        }

        var saved = await SaveOnceAsync(WebhookOutcome.LatePaymentRefunded);
        if (saved.Data != WebhookOutcome.LatePaymentRefunded)
            return saved;

        // A refund belongs to one order, so a donation's payment goes back in one refund per order (their totals add up to it).
        foreach (var order in orders)
            await RefundAsync(payment, order, payment.DonationId.HasValue ? order.TotalAmount : payment.Amount,
                payment.DonationId.HasValue ? $"refund-payment-{payment.Id}-{order.Id}" : $"refund-payment-{payment.Id}",
                "Payment arrived after the order was cancelled or already paid");
        return saved;
    }

    public async Task<ServiceResult> RefundOrderAsync(int orderId, DateTimeOffset? now = null) =>
        await RefundOrderAsync(orderId, now ?? DateTimeOffset.UtcNow, manual: false);

    // An administrator retries a refund the timer gave up on (or any failed one) after fixing its cause.
    // Same idempotency key as the timer's attempts, so the money can never be refunded twice.
    public async Task<ServiceResult> RetryRefundAsync(int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null)
            return ServiceResult.NotFound();
        if (order.Status != OrderStatus.Failed || order.Source != OrderSource.DonorPurchase || !order.TrackDelivery)
            return ServiceResult.Conflict(ErrorCodes.InvalidState);
        return await RefundOrderAsync(orderId, DateTimeOffset.UtcNow, manual: true);
    }

    private async Task<ServiceResult> RefundOrderAsync(int orderId, DateTimeOffset now, bool manual)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null)
            return ServiceResult.NotFound();
        if (order.Status != OrderStatus.Failed || order.Source == OrderSource.RestaurantSurplus)
            return ServiceResult.Success();

        if (order.Source == OrderSource.RestaurantCredit)
        {
            // BR-21: after pickup the restaurant was paid for the meals, so the credit is not given back.
            if (order.Deliveries.Any(d => d.PickedUpAt != null))
                return ServiceResult.Success();
            var at = DateTimeOffset.UtcNow;
            await _ledgerService.ReturnCreditAsync(order, at);
            _orderService.ChangeStatus(order, OrderStatus.Refunded, at);
            _notificationService.Add(order.Restaurant.UserId, NotificationType.OrderRefunded, order.Id);
            await _orderRepository.SaveChangesAsync();
            return ServiceResult.Success();
        }

        var payment = await _paymentRepository.GetSucceededForOrderAsync(order.Id);
        if (payment == null)
        {
            _logger.LogError("Failed order {OrderId} has no captured payment to refund.", order.Id);
            return ServiceResult.Conflict(ErrorCodes.InvalidState);
        }

        // Owner decision 2026-12-25: a donor who chose not to track leaves the money of a failed order to the platform.
        if (!order.TrackDelivery)
            return await KeepForPlatformAsync(order);

        var outcome = await RefundAsync(payment, order, order.TotalAmount, $"refund-order-{order.Id}", "Order failed (BR-08)", now, manual);
        if (outcome == RefundOutcome.Refused)
            return ServiceResult.Conflict(ErrorCodes.RefundRefused);
        if (outcome != RefundOutcome.Succeeded)
            return ServiceResult.Unavailable();

        // Failed before pickup: the restaurant's held money goes back to the donor with the refund.
        await _payoutService.CancelHeldRestaurantPayoutAsync(order.Id);
        _orderService.ChangeStatus(order, OrderStatus.Refunded, DateTimeOffset.UtcNow);
        if (order.DonorId.HasValue)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderRefunded, order.Id);
        await _orderRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    private enum RefundOutcome { Succeeded, Refused, Unavailable, Waiting }

    // The order stays Failed. Before pickup the restaurant's held money is kept too; after pickup it has earned it.
    private async Task<ServiceResult> KeepForPlatformAsync(Order order)
    {
        if (order.KeptByPlatformAt.HasValue)
            return ServiceResult.Success();
        order.KeptByPlatformAt = DateTimeOffset.UtcNow;
        await _payoutService.CancelHeldRestaurantPayoutAsync(order.Id);
        if (order.DonorId.HasValue)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderMoneyKept, order.Id);
        await _orderRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    // One Refund row per key; a failed attempt is retried later with the same row. Never more than what was captured.
    // Paymob's refusals are counted: after MaxRefundRefusals the timer stops and every administrator is told once.
    // A network error or timeout is not an answer, so it is not counted; the timer waits OutageRetryDelay instead.
    private async Task<RefundOutcome> RefundAsync(Payment payment, Order order, decimal amount, string key, string reason,
        DateTimeOffset? now = null, bool manual = false)
    {
        var at = now ?? DateTimeOffset.UtcNow;
        var refund = await _paymentRepository.GetRefundByKeyAsync(key);
        if (refund?.Status == RefundStatus.Succeeded)
            return RefundOutcome.Succeeded;
        if (refund != null && !manual && (refund.Status == RefundStatus.NeedsAdmin || refund.NextAttemptAt > at))
            return RefundOutcome.Waiting;

        var alreadyRefunded = payment.Refunds.Where(r => r.Status == RefundStatus.Succeeded && r.IdempotencyKey != key).Sum(r => r.Amount);
        var toRefund = Math.Min(amount, payment.Amount - alreadyRefunded);
        if (toRefund <= 0)
        {
            _logger.LogError("Nothing left to refund on payment {PaymentId}.", payment.Id);
            return RefundOutcome.Unavailable;
        }

        if (refund == null)
        {
            refund = new Refund
            {
                PaymentId = payment.Id,
                OrderId = order.Id,
                Amount = toRefund,
                Reason = reason,
                Status = RefundStatus.Pending,
                IdempotencyKey = key,
                CreatedAt = DateTimeOffset.UtcNow
            };
            _paymentRepository.AddRefund(refund);
            await _paymentRepository.SaveChangesAsync();
        }

        GatewayRefundResult? result = null;
        if (_gateway.IsConfigured && payment.TransactionRef != null)
        {
            try
            {
                result = await _gateway.RefundAsync(payment.TransactionRef, refund.Amount);
                refund.RefundRef = result.RefundRef;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Refund {Key} got no answer from the gateway; it will be retried later.", key);
            }
        }

        RefundOutcome outcome;
        if (result?.Succeeded == true)
        {
            refund.Status = RefundStatus.Succeeded;
            refund.NextAttemptAt = null;
            payment.Status = alreadyRefunded + refund.Amount >= payment.Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
            outcome = RefundOutcome.Succeeded;
        }
        else if (result?.Refused == true)
        {
            refund.Attempts++;
            refund.NextAttemptAt = null;
            if (refund.Status != RefundStatus.NeedsAdmin && refund.Attempts >= MaxRefundRefusals)
            {
                refund.Status = RefundStatus.NeedsAdmin;
                _logger.LogError("Refund {Key} was refused {Attempts} times; an administrator must retry it.", key, refund.Attempts);
                await _notificationService.AddForAdminsAsync(NotificationType.RefundFailed, order.Id);
            }
            else if (refund.Status != RefundStatus.NeedsAdmin)
            {
                refund.Status = RefundStatus.Failed;
            }
            outcome = RefundOutcome.Refused;
        }
        else
        {
            // No answer (network error, timeout, 5xx) or no gateway: not counted, retried after a pause.
            if (refund.Status != RefundStatus.NeedsAdmin)
                refund.Status = RefundStatus.Failed;
            refund.NextAttemptAt = at.Add(OutageRetryDelay);
            outcome = RefundOutcome.Unavailable;
        }

        await _paymentRepository.SaveChangesAsync();
        return outcome;
    }

    // The filtered unique index on TransactionRef stops a second save of the same transaction (two webhooks at once).
    private async Task<ServiceResult<WebhookOutcome>> SaveOnceAsync(WebhookOutcome outcome)
    {
        try
        {
            await _paymentRepository.SaveChangesAsync();
            return ServiceResult<WebhookOutcome>.Success(outcome);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Webhook already processed by a parallel call.");
            return ServiceResult<WebhookOutcome>.Success(WebhookOutcome.DuplicateIgnored);
        }
    }

    private static long ToCents(decimal amount) => (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
}
