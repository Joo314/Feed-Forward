using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// BR-07 timers (run every minute by OrderTimerWorker). Each order is saved on its own, so one bad order never stops the rest.
//   PendingPayment > PaymentTimeout                          → Cancelled, meals released (T2)
//   Paid and the pickup window is over                       → Failed (T14)
//   ReadyForPickup / Reassigned, no accept > AcceptTimeout   → Reassigned, attempt + 1 (T5 / T8), new offer round
//   Assigned, not picked up > PickupTimeout or window over   → Reassigned, attempt + 1 (T6)
//   Reassigned with attempts = Max or window over            → Failed (T9)
//   PickedUp, not delivered > DeliveryTimeout                → Failed, provider flagged, no reassign (T13)
//   Failed donor purchase not refunded yet                   → refund (BR-08, T19), retried every run;
//                                                              an untracked order's money stays with the platform
// Meals whose pickup window is over become Expired.
public class OrderTimerService : IOrderTimerService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IMealRepository _mealRepository;
    private readonly IDeliveryProviderRepository _providerRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IOrderService _orderService;
    private readonly IOfferService _offerService;
    private readonly IDonationService _donationService;
    private readonly IPaymentService _paymentService;
    private readonly IPayoutService _payoutService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<OrderTimerService> _logger;

    public OrderTimerService(
        IOrderRepository orderRepository,
        IMealRepository mealRepository,
        IDeliveryProviderRepository providerRepository,
        ISettingsRepository settingsRepository,
        IOrderService orderService,
        IOfferService offerService,
        IDonationService donationService,
        IPaymentService paymentService,
        IPayoutService payoutService,
        INotificationService notificationService,
        ILogger<OrderTimerService> logger)
    {
        _orderRepository = orderRepository;
        _mealRepository = mealRepository;
        _providerRepository = providerRepository;
        _settingsRepository = settingsRepository;
        _orderService = orderService;
        _offerService = offerService;
        _donationService = donationService;
        _paymentService = paymentService;
        _payoutService = payoutService;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<int> RunAsync(DateTimeOffset now)
    {
        var settings = await _settingsRepository.GetCurrentFeesAsync(now);
        var changed = 0;

        foreach (var orderId in await _orderRepository.GetDueForTimersAsync(now, settings))
        {
            try
            {
                if (await RunForOrderAsync(orderId, now, settings))
                    changed++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Timer failed for order {OrderId}; it will be tried again next run.", orderId);
            }
        }

        foreach (var meal in await _mealRepository.GetPastPickupAsync(now))
            meal.Status = MealStatus.Expired;
        await _mealRepository.SaveChangesAsync();

        return changed;
    }

    private async Task<bool> RunForOrderAsync(int orderId, DateTimeOffset now, FeeSetting settings)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null)
            return false;

        var windowOver = order.PickupUntil() <= now;
        var activeDelivery = order.Deliveries.FirstOrDefault(d => d.Status == DeliveryStatus.Active);

        switch (order.Status)
        {
            case OrderStatus.PendingPayment when order.StatusChangedAt.AddMinutes(settings.PaymentTimeoutMin) <= now:
                if (order.DonationId.HasValue)
                {
                    await _donationService.ExpireAsync(order.DonationId.Value, now);
                    return true;
                }
                _orderService.ChangeStatus(order, OrderStatus.Cancelled, now);
                _orderService.ReleaseStock(order, now);
                await _orderRepository.SaveChangesAsync();
                return true;

            case OrderStatus.Paid when windowOver:
                return await FailAsync(order, now);

            case OrderStatus.ReadyForPickup or OrderStatus.Reassigned
                when windowOver || order.AttemptCount >= settings.MaxReassignAttempts
                     || order.StatusChangedAt.AddMinutes(settings.AcceptTimeoutMin) <= now:
                return await ReassignAsync(order, now, settings, windowOver);

            case OrderStatus.Assigned when activeDelivery != null
                                          && (windowOver || activeDelivery.AssignedAt.AddMinutes(settings.PickupTimeoutMin) <= now):
                activeDelivery.Status = DeliveryStatus.Expired;
                activeDelivery.FailureReason = windowOver ? "Pickup window ended" : "Not picked up in time";
                return await ReassignAsync(order, now, settings, windowOver);

            case OrderStatus.PickedUp when activeDelivery?.PickedUpAt != null
                                          && activeDelivery.PickedUpAt.Value.AddMinutes(settings.DeliveryTimeoutMin) <= now:
                activeDelivery.Status = DeliveryStatus.Failed;
                activeDelivery.FailureReason = "Not delivered in time";
                activeDelivery.CaptureTokenHash = null;
                activeDelivery.CaptureTokenExpiresAt = null;
                var provider = await _providerRepository.GetByIdAsync(activeDelivery.ProviderId);
                if (provider != null)
                {
                    provider.IsFlagged = true;
                    provider.FlagReason = $"Order {order.Id} not delivered within {settings.DeliveryTimeoutMin} minutes";
                }
                // Owner decision 2026-12-16: the provider took the meals; minus the order's points, no refund.
                await _payoutService.AddProviderPenaltyAsync(order, activeDelivery, now);
                return await FailAsync(order, now);

            case OrderStatus.Failed when order.Source != OrderSource.RestaurantSurplus:
                return (await _paymentService.RefundOrderAsync(order.Id, now)).Succeeded && order.Status == OrderStatus.Refunded;

            default:
                return false;
        }
    }

    // T5 / T6 / T8, then T9 when no attempt is left or the pickup window is over.
    private async Task<bool> ReassignAsync(Order order, DateTimeOffset now, FeeSetting settings, bool windowOver)
    {
        if (order.Status != OrderStatus.Reassigned || (!windowOver && order.AttemptCount < settings.MaxReassignAttempts))
        {
            _orderService.ChangeStatus(order, OrderStatus.Reassigned, now);
            order.AttemptCount++;
        }

        if (windowOver || order.AttemptCount >= settings.MaxReassignAttempts)
            return await FailAsync(order, now);

        await _offerService.StartRoundAsync(order, now);
        if (order.DonorId.HasValue && order.TrackDelivery)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderReassigned, order.Id);
        await _orderRepository.SaveChangesAsync();
        return true;
    }

    // Failed always ends (BR-08): save the failure first, then refund (a refund error is retried next run).
    private async Task<bool> FailAsync(Order order, DateTimeOffset now)
    {
        _orderService.ChangeStatus(order, OrderStatus.Failed, now);
        if (order.DonorId.HasValue && order.TrackDelivery)
            _notificationService.Add(order.DonorId.Value, NotificationType.OrderFailed, order.Id);
        await _orderRepository.SaveChangesAsync();

        if (order.Source != OrderSource.RestaurantSurplus)
            await _paymentService.RefundOrderAsync(order.Id, now);
        return true;
    }
}
