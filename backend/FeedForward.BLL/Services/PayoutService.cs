using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Payouts;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// BR-21 (owner decisions 2026-12-10, 2026-12-16): the restaurant's money is held from the donor's payment and becomes
// payable at pickup (cancelled if the order fails first); the provider earns the delivery points after the photo is
// accepted. Payable money is sent by Paymob Payouts when configured, otherwise the admin transfers it by hand
// (InstaPay / wallet) and settles it with the transfer reference. Never a fake success.
public class PayoutService : IPayoutService
{
    public const int MaxAttempts = 5;
    public const int BatchSize = 20;
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan UnderReviewDelay = TimeSpan.FromHours(1);

    private readonly IPayoutRepository _payoutRepository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly IDeliveryProviderRepository _providerRepository;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly IPayoutGateway _gateway;
    private readonly INotificationService _notificationService;
    private readonly ILogger<PayoutService> _logger;

    public PayoutService(
        IPayoutRepository payoutRepository,
        IRestaurantRepository restaurantRepository,
        IDeliveryProviderRepository providerRepository,
        ILedgerRepository ledgerRepository,
        IPayoutGateway gateway,
        INotificationService notificationService,
        ILogger<PayoutService> logger)
    {
        _payoutRepository = payoutRepository;
        _restaurantRepository = restaurantRepository;
        _providerRepository = providerRepository;
        _ledgerRepository = ledgerRepository;
        _gateway = gateway;
        _notificationService = notificationService;
        _logger = logger;
    }

    public static string RestaurantKey(int orderId) => $"payout-restaurant-order-{orderId}";
    public static string ProviderKey(int deliveryId) => $"payout-provider-delivery-{deliveryId}";
    public static string PenaltyKey(int deliveryId) => $"penalty-provider-delivery-{deliveryId}";

    public async Task HoldRestaurantPayoutAsync(Order order, DateTimeOffset now)
    {
        if (order.Source != OrderSource.DonorPurchase || order.MealsTotal <= 0)
            return;
        var key = RestaurantKey(order.Id);
        if (await _payoutRepository.ExistsAsync(key))
            return;

        _payoutRepository.Add(new Payout
        {
            PayeeType = PayeeType.Restaurant,
            RestaurantId = order.RestaurantId,
            OrderId = order.Id,
            Amount = order.MealsTotal,
            Status = PayoutStatus.OnHold,
            IdempotencyKey = key,
            CreatedAt = now,
            DueAt = now
        });
    }

    public async Task CancelHeldRestaurantPayoutAsync(int orderId)
    {
        var payout = await _payoutRepository.GetRestaurantPayoutAsync(orderId);
        if (payout?.Status != PayoutStatus.OnHold)
            return;
        payout.Status = PayoutStatus.Cancelled;
        payout.LastError = "ORDER_FAILED";
    }

    public async Task AddRestaurantPayoutAsync(Order order, DateTimeOffset now)
    {
        if (order.Source == OrderSource.RestaurantSurplus || order.MealsTotal <= 0)
            return;
        var held = await _payoutRepository.GetRestaurantPayoutAsync(order.Id);
        if (held != null)
        {
            if (held.Status == PayoutStatus.OnHold)
            {
                held.Status = PayoutStatus.Pending;
                held.DueAt = now;
            }
            return;
        }
        var key = RestaurantKey(order.Id);
        if (await _payoutRepository.ExistsAsync(key))
            return;

        _payoutRepository.Add(new Payout
        {
            PayeeType = PayeeType.Restaurant,
            RestaurantId = order.RestaurantId,
            OrderId = order.Id,
            Amount = order.MealsTotal,
            Status = PayoutStatus.Pending,
            IdempotencyKey = key,
            CreatedAt = now,
            DueAt = now
        });
    }

    public async Task AddProviderPayoutAsync(Order order, Delivery delivery, DateTimeOffset now)
    {
        if (order.DeliveryShare <= 0)
            return;
        var key = ProviderKey(delivery.Id);
        if (await _payoutRepository.ExistsAsync(key))
            return;

        if (order.Source != OrderSource.DonorPurchase)
            await ChargeDeliveryFundAsync(order, delivery, now);

        _payoutRepository.Add(new Payout
        {
            PayeeType = PayeeType.DeliveryProvider,
            ProviderId = delivery.ProviderId,
            OrderId = order.Id,
            DeliveryId = delivery.Id,
            Amount = order.DeliveryShare,
            Points = order.DeliveryPoints > 0 ? order.DeliveryPoints : null,
            Status = PayoutStatus.Pending,
            IdempotencyKey = key,
            CreatedAt = now,
            // Donor purchases can still be reported for 24 h (BR-09): pay the provider after that.
            DueAt = order.Source == OrderSource.DonorPurchase ? now + ReportService.ReportWindow : now
        });
    }

    // Owner decision 2026-12-16: the provider took the meals but the delivery failed (photo rejected, report confirmed,
    // not delivered in time). The donor is refunded and the restaurant keeps its money, so the provider owes the meals'
    // value: a negative payout. While a provider owes money it cannot accept orders. Once per delivery.
    public async Task AddProviderPenaltyAsync(Order order, Delivery delivery, DateTimeOffset now)
    {
        if (order.Source == OrderSource.RestaurantSurplus || order.MealsTotal <= 0 || delivery.PickedUpAt == null)
            return;
        var key = PenaltyKey(delivery.Id);
        if (await _payoutRepository.ExistsAsync(key))
            return;

        _payoutRepository.Add(new Payout
        {
            PayeeType = PayeeType.DeliveryProvider,
            ProviderId = delivery.ProviderId,
            OrderId = order.Id,
            DeliveryId = delivery.Id,
            Amount = -order.MealsTotal,
            Points = order.PointValue > 0 ? -(int)Math.Ceiling(order.MealsTotal / order.PointValue) : null,
            Status = PayoutStatus.Pending,
            IdempotencyKey = key,
            LastError = "PENALTY",
            CreatedAt = now,
            DueAt = now
        });
    }

    // The admin overturned a rejection: an unpaid debt is cancelled; a debt already paid is given back.
    public async Task ReverseProviderPenaltyAsync(int deliveryId, DateTimeOffset now)
    {
        var penalty = await _payoutRepository.GetByKeyAsync(PenaltyKey(deliveryId));
        if (penalty == null)
            return;
        if (penalty.Status == PayoutStatus.Pending)
        {
            penalty.Status = PayoutStatus.Cancelled;
            penalty.LastError = "PENALTY_OVERTURNED";
            return;
        }
        var key = $"penalty-return-delivery-{deliveryId}";
        if (penalty.Status != PayoutStatus.Sent || await _payoutRepository.ExistsAsync(key))
            return;
        _payoutRepository.Add(new Payout
        {
            PayeeType = PayeeType.DeliveryProvider,
            ProviderId = penalty.ProviderId,
            OrderId = penalty.OrderId,
            DeliveryId = deliveryId,
            Amount = -penalty.Amount,
            Points = -penalty.Points,
            Status = PayoutStatus.Pending,
            IdempotencyKey = key,
            CreatedAt = now,
            DueAt = now
        });
    }

    // Sum of the provider's unsettled payouts; below zero = it owes the platform and cannot accept orders.
    public async Task<decimal> GetProviderBalanceAsync(int providerId) =>
        await _payoutRepository.GetTotalAsync(null, providerId, PayoutStatus.Pending);

    public async Task CancelProviderPayoutAsync(int deliveryId)
    {
        var payout = await _payoutRepository.GetPendingProviderPayoutAsync(deliveryId);
        if (payout == null)
            return;
        payout.Status = PayoutStatus.Cancelled;
        payout.LastError = "REPORT_CONFIRMED";
    }

    // BR-17: the fund pays first; a shortfall becomes an Advance owed by the restaurant.
    private async Task ChargeDeliveryFundAsync(Order order, Delivery delivery, DateTimeOffset now)
    {
        const string reason = "Delivery payout";
        if (await _ledgerRepository.HasEntryAsync(order.RestaurantId, LedgerAccount.DeliveryFund, order.Id, delivery.Id, reason)
            || await _ledgerRepository.HasEntryAsync(order.RestaurantId, LedgerAccount.Advance, order.Id, delivery.Id, reason))
            return;

        var balances = await _ledgerRepository.GetBalancesAsync(order.RestaurantId);
        var fromFund = Math.Min(Math.Max(balances[LedgerAccount.DeliveryFund], 0m), order.DeliveryShare);
        var shortfall = order.DeliveryShare - fromFund;

        if (fromFund > 0)
            _ledgerRepository.Add(Entry(order, delivery, LedgerAccount.DeliveryFund, -fromFund, reason, now));
        if (shortfall > 0)
            _ledgerRepository.Add(Entry(order, delivery, LedgerAccount.Advance, shortfall, reason, now));
    }

    private static RestaurantLedgerEntry Entry(Order order, Delivery delivery, LedgerAccount account, decimal amount, string reason, DateTimeOffset now) => new()
    {
        RestaurantId = order.RestaurantId,
        Account = account,
        Amount = amount,
        Reason = reason,
        OrderId = order.Id,
        DeliveryId = delivery.Id,
        CreatedAt = now
    };

    public async Task<int> SendDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!_gateway.IsConfigured)
            return 0;

        var due = await _payoutRepository.GetDueAsync(now, BatchSize);
        foreach (var payout in due)
        {
            if (cancellationToken.IsCancellationRequested)
                break;
            await SendOneAsync(payout, now, cancellationToken);
            await _payoutRepository.SaveChangesAsync();
        }
        return due.Count;
    }

    private async Task SendOneAsync(Payout payout, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // A report is open on this order: wait for the admin's decision.
        if (payout.PayeeType == PayeeType.DeliveryProvider && payout.Order.Status == OrderStatus.UnderReview)
        {
            payout.DueAt = now + UnderReviewDelay;
            return;
        }

        var (wallet, issuer, name, userId) = Payee(payout);
        if (wallet == null || issuer == null)
        {
            payout.LastError = "NO_WALLET";
            return;
        }

        try
        {
            // After an earlier attempt, ask Paymob first so a transfer is never sent twice.
            if (payout.Attempts > 0)
            {
                var earlier = await _gateway.InquireAsync(payout.IdempotencyKey, cancellationToken);
                if (earlier is { State: PayoutTransferState.Sent or PayoutTransferState.Pending })
                {
                    await ApplyAsync(payout, earlier, wallet, userId, now);
                    return;
                }
            }

            payout.Attempts++;
            var result = await _gateway.SendAsync(new PayoutTransferRequest(payout.IdempotencyKey, payout.Amount, issuer.Value, wallet, name), cancellationToken);
            await ApplyAsync(payout, result, wallet, userId, now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Payout {PayoutId} could not be sent.", payout.Id);
            if (payout.Attempts == 0)
                payout.Attempts = 1;
            await FailAsync(payout, "GATEWAY_ERROR", now);
        }
    }

    private async Task ApplyAsync(Payout payout, PayoutTransferResult result, string wallet, int userId, DateTimeOffset now)
    {
        payout.GatewayRef = result.GatewayRef ?? payout.GatewayRef;
        payout.WalletNumber = wallet;
        switch (result.State)
        {
            case PayoutTransferState.Sent:
                payout.Status = PayoutStatus.Sent;
                payout.SentAt = now;
                payout.LastError = null;
                _notificationService.Add(userId, NotificationType.PayoutSent, payout.OrderId);
                break;
            case PayoutTransferState.Pending:
                payout.DueAt = now + RetryDelay;
                break;
            default:
                await FailAsync(payout, result.Error ?? "FAILED", now);
                break;
        }
    }

    private async Task FailAsync(Payout payout, string error, DateTimeOffset now)
    {
        payout.LastError = error.Length <= 200 ? error : error[..200];
        if (payout.Attempts >= MaxAttempts)
        {
            payout.Status = PayoutStatus.Failed;
            await _notificationService.AddForAdminsAsync(NotificationType.PayoutFailed, payout.OrderId);
        }
        else
            payout.DueAt = now + RetryDelay * payout.Attempts;
    }

    private static (string? Wallet, WalletIssuer? Issuer, string Name, int UserId) Payee(Payout payout) =>
        payout.PayeeType == PayeeType.Restaurant
            ? (payout.Restaurant!.PayoutWallet, payout.Restaurant.PayoutIssuer, payout.Restaurant.Name, payout.Restaurant.UserId)
            : (payout.Provider!.PayoutWallet, payout.Provider.PayoutIssuer, payout.Provider.User.Name, payout.Provider.UserId);

    // Manual settlement: what the platform owes each payee now.
    public async Task<List<PayeeBalanceResponse>> GetDueBalancesAsync()
    {
        var balances = await _payoutRepository.GetDueBalancesAsync(DateTimeOffset.UtcNow);
        var result = new List<PayeeBalanceResponse>(balances.Count);
        foreach (var b in balances)
        {
            var response = new PayeeBalanceResponse { PayeeType = b.PayeeType, Amount = b.Amount, Points = b.Points, PayoutCount = b.Count };
            if (b.PayeeType == PayeeType.Restaurant)
            {
                var restaurant = await _restaurantRepository.GetByIdAsync(b.RestaurantId!.Value);
                response.PayeeId = b.RestaurantId.Value;
                response.PayeeName = restaurant?.Name ?? string.Empty;
                response.WalletNumber = restaurant?.PayoutWallet;
                response.Issuer = restaurant?.PayoutIssuer;
            }
            else
            {
                var provider = await _providerRepository.GetWithUserAsync(b.ProviderId!.Value);
                response.PayeeId = b.ProviderId.Value;
                response.PayeeName = provider?.User.Name ?? string.Empty;
                response.WalletNumber = provider?.PayoutWallet;
                response.Issuer = provider?.PayoutIssuer;
            }
            result.Add(response);
        }
        return result;
    }

    // Manual settlement: the admin transferred the payee's due money by hand (or received a provider's debt); every due
    // payout becomes Sent with the transfer reference. Nothing due → 409 INVALID_STATE.
    public async Task<ServiceResult<SettlementResponse>> SettleAsync(SettlePayeeRequest request)
    {
        var payeeType = request.PayeeType!.Value;
        var payeeId = request.PayeeId!.Value;
        var now = DateTimeOffset.UtcNow;
        var due = await _payoutRepository.GetDueForPayeeAsync(payeeType, payeeId, now);
        // Net > 0: the admin sent the payee money. Net < 0: a provider paid back its debt to the admin.
        if (due.Count == 0 || due.Sum(p => p.Amount) == 0)
            return ServiceResult<SettlementResponse>.Conflict(ErrorCodes.InvalidState);

        string? wallet;
        int userId;
        if (payeeType == PayeeType.Restaurant)
        {
            var restaurant = (await _restaurantRepository.GetByIdAsync(payeeId))!;
            (wallet, userId) = (restaurant.PayoutWallet, restaurant.UserId);
        }
        else
        {
            var provider = (await _providerRepository.GetWithUserAsync(payeeId))!;
            (wallet, userId) = (provider.PayoutWallet, provider.UserId);
        }

        var reference = $"MANUAL:{request.TransferRef!.Trim()}";
        foreach (var payout in due)
        {
            payout.Status = PayoutStatus.Sent;
            payout.SentAt = now;
            payout.GatewayRef = reference.Length <= 100 ? reference : reference[..100];
            payout.WalletNumber = wallet ?? payout.WalletNumber;
            if (payout.Amount > 0)
            {
                payout.LastError = null;
                _notificationService.Add(userId, NotificationType.PayoutSent, payout.OrderId);
            }
        }
        await _payoutRepository.SaveChangesAsync();

        return ServiceResult<SettlementResponse>.Success(new SettlementResponse
        {
            PayeeType = payeeType,
            PayeeId = payeeId,
            Amount = due.Sum(p => p.Amount),
            Points = due.Sum(p => p.Points ?? 0),
            PayoutCount = due.Count,
            TransferRef = reference,
            SentAt = now
        });
    }

    public async Task<EarningsResponse> GetProviderEarningsAsync(int userId, PageRequest request)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        if (provider == null)
            return new EarningsResponse();
        var page = await _payoutRepository.GetPageAsync(PayeeType.DeliveryProvider, null, provider.Id, null, request.Page, request.PageSize);
        return new EarningsResponse
        {
            SentTotal = await _payoutRepository.GetTotalAsync(null, provider.Id, PayoutStatus.Sent),
            PendingTotal = await _payoutRepository.GetTotalAsync(null, provider.Id, PayoutStatus.Pending),
            SentPoints = await _payoutRepository.GetPointsAsync(provider.Id, PayoutStatus.Sent),
            PendingPoints = await _payoutRepository.GetPointsAsync(provider.Id, PayoutStatus.Pending),
            HasWallet = provider.PayoutWallet != null,
            Payouts = PagedResult<PayoutResponse>.From(page, request.PageSize, p => Fill(new PayoutResponse(), p))
        };
    }

    public async Task<EarningsResponse> GetRestaurantPayoutsAsync(int userId, PageRequest request)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null)
            return new EarningsResponse();
        var page = await _payoutRepository.GetPageAsync(PayeeType.Restaurant, restaurant.Id, null, null, request.Page, request.PageSize);
        return new EarningsResponse
        {
            SentTotal = await _payoutRepository.GetTotalAsync(restaurant.Id, null, PayoutStatus.Sent),
            PendingTotal = await _payoutRepository.GetTotalAsync(restaurant.Id, null, PayoutStatus.Pending),
            OnHoldTotal = await _payoutRepository.GetTotalAsync(restaurant.Id, null, PayoutStatus.OnHold),
            HasWallet = restaurant.PayoutWallet != null,
            Payouts = PagedResult<PayoutResponse>.From(page, request.PageSize, p => Fill(new PayoutResponse(), p))
        };
    }

    public async Task<PayoutWalletResponse> GetWalletAsync(int userId)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant != null)
            return new PayoutWalletResponse { WalletNumber = restaurant.PayoutWallet, Issuer = restaurant.PayoutIssuer };
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        return new PayoutWalletResponse { WalletNumber = provider?.PayoutWallet, Issuer = provider?.PayoutIssuer };
    }

    public async Task<ServiceResult<PayoutWalletResponse>> UpdateWalletAsync(int userId, UpdatePayoutWalletRequest request)
    {
        var wallet = request.WalletNumber!.Trim();
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant != null)
        {
            restaurant.PayoutWallet = wallet;
            restaurant.PayoutIssuer = request.Issuer;
            await _restaurantRepository.SaveChangesAsync();
        }
        else
        {
            var provider = await _providerRepository.GetByUserIdAsync(userId);
            if (provider == null)
                return ServiceResult<PayoutWalletResponse>.NotFound();
            provider.PayoutWallet = wallet;
            provider.PayoutIssuer = request.Issuer;
            await _providerRepository.SaveChangesAsync();
        }

        return ServiceResult<PayoutWalletResponse>.Success(new PayoutWalletResponse { WalletNumber = wallet, Issuer = request.Issuer });
    }

    public async Task<PagedResult<AdminPayoutResponse>> ListAsync(ListPayoutsRequest request)
    {
        var page = await _payoutRepository.GetPageAsync(request.PayeeType, request.RestaurantId, request.ProviderId, request.Status, request.Page, request.PageSize);
        return PagedResult<AdminPayoutResponse>.From(page, request.PageSize, ToAdmin);
    }

    // FR-22.2: a Failed payout goes back to Pending; Paymob is asked first, so it is never paid twice.
    public async Task<ServiceResult<AdminPayoutResponse>> RetryAsync(int payoutId)
    {
        var payout = await _payoutRepository.GetByIdAsync(payoutId);
        if (payout == null)
            return ServiceResult<AdminPayoutResponse>.NotFound();
        if (payout.Status != PayoutStatus.Failed)
            return ServiceResult<AdminPayoutResponse>.Conflict(ErrorCodes.InvalidState);

        payout.Status = PayoutStatus.Pending;
        payout.Attempts = 1;
        payout.LastError = null;
        payout.DueAt = DateTimeOffset.UtcNow;
        await _payoutRepository.SaveChangesAsync();
        return ServiceResult<AdminPayoutResponse>.Success(ToAdmin(payout));
    }

    private static T Fill<T>(T response, Payout p) where T : PayoutResponse
    {
        response.Id = p.Id;
        response.PayeeType = p.PayeeType;
        response.RestaurantId = p.RestaurantId;
        response.ProviderId = p.ProviderId;
        response.PayeeName = p.Restaurant?.Name ?? p.Provider?.User?.Name ?? string.Empty;
        response.OrderId = p.OrderId;
        response.DeliveryId = p.DeliveryId;
        response.Amount = p.Amount;
        response.Points = p.Points;
        response.Status = p.Status;
        response.WalletNumber = p.WalletNumber;
        response.CreatedAt = p.CreatedAt;
        response.DueAt = p.DueAt;
        response.SentAt = p.SentAt;
        return response;
    }

    private static AdminPayoutResponse ToAdmin(Payout p)
    {
        var response = Fill(new AdminPayoutResponse(), p);
        response.Attempts = p.Attempts;
        response.LastError = p.LastError;
        response.GatewayRef = p.GatewayRef;
        return response;
    }
}
