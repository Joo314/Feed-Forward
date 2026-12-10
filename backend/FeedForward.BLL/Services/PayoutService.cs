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

// BR-21 (owner decision 2026-12-10): restaurant paid at pickup, provider paid after the photo is accepted.
// Not configured gateway or no wallet → the payout waits as Pending; never a fake success.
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

    public async Task AddRestaurantPayoutAsync(Order order, DateTimeOffset now)
    {
        if (order.Source == OrderSource.RestaurantSurplus || order.MealsTotal <= 0)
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
            Status = PayoutStatus.Pending,
            IdempotencyKey = key,
            CreatedAt = now,
            // Donor purchases can still be reported for 24 h (BR-09): pay the provider after that.
            DueAt = order.Source == OrderSource.DonorPurchase ? now + ReportService.ReportWindow : now
        });
    }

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
