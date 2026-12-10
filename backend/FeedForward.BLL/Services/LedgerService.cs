using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Funds;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

public class LedgerService : ILedgerService
{
    public const string DonationReason = "Donation";
    public const string AdvanceRepaidReason = "Advance repaid";
    public const string CreditUsedReason = "Order from meal credit";
    public const string CreditReturnedReason = "Credit returned (order failed)";

    private readonly ILedgerRepository _ledgerRepository;
    private readonly IRestaurantRepository _restaurantRepository;

    public LedgerService(ILedgerRepository ledgerRepository, IRestaurantRepository restaurantRepository)
    {
        _ledgerRepository = ledgerRepository;
        _restaurantRepository = restaurantRepository;
    }

    public async Task<ServiceResult<LedgerResponse>> GetMineAsync(int userId, ListLedgerRequest request)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null)
            return ServiceResult<LedgerResponse>.NotFound();

        var balances = await _ledgerRepository.GetBalancesAsync(restaurant.Id);
        var page = await _ledgerRepository.GetEntriesPageAsync(restaurant.Id, request.Account, request.Page, request.PageSize);
        return ServiceResult<LedgerResponse>.Success(new LedgerResponse
        {
            DeliveryFund = balances[LedgerAccount.DeliveryFund],
            MealCredit = balances[LedgerAccount.MealCredit],
            Advance = balances[LedgerAccount.Advance],
            Entries = PagedResult<LedgerEntryResponse>.From(page, request.PageSize, e => new LedgerEntryResponse
            {
                Id = e.Id,
                Account = e.Account,
                Amount = e.Amount,
                Reason = e.Reason,
                RestaurantDonationId = e.RestaurantDonationId,
                OrderId = e.OrderId,
                DeliveryId = e.DeliveryId,
                CreatedAt = e.CreatedAt
            })
        });
    }

    public async Task AddDonationAsync(RestaurantDonation donation, DateTimeOffset now)
    {
        var balances = await _ledgerRepository.GetBalancesAsync(donation.RestaurantId);
        var repay = Math.Min(Math.Max(balances[LedgerAccount.Advance], 0m), donation.DeliveryAmount);

        if (repay > 0)
            _ledgerRepository.Add(Entry(donation, LedgerAccount.Advance, -repay, AdvanceRepaidReason, now));
        if (donation.DeliveryAmount - repay > 0)
            _ledgerRepository.Add(Entry(donation, LedgerAccount.DeliveryFund, donation.DeliveryAmount - repay, DonationReason, now));
        if (donation.MealsAmount > 0)
            _ledgerRepository.Add(Entry(donation, LedgerAccount.MealCredit, donation.MealsAmount, DonationReason, now));
    }

    public void TakeCredit(Order order, DateTimeOffset now) =>
        _ledgerRepository.Add(new RestaurantLedgerEntry
        {
            RestaurantId = order.RestaurantId,
            Account = LedgerAccount.MealCredit,
            Amount = -order.MealsTotal,
            Reason = CreditUsedReason,
            Order = order,
            CreatedAt = now
        });

    public async Task ReturnCreditAsync(Order order, DateTimeOffset now)
    {
        if (await _ledgerRepository.HasEntryAsync(order.RestaurantId, LedgerAccount.MealCredit, order.Id, null, CreditReturnedReason))
            return;
        _ledgerRepository.Add(new RestaurantLedgerEntry
        {
            RestaurantId = order.RestaurantId,
            Account = LedgerAccount.MealCredit,
            Amount = order.MealsTotal,
            Reason = CreditReturnedReason,
            OrderId = order.Id,
            CreatedAt = now
        });
    }

    private static RestaurantLedgerEntry Entry(RestaurantDonation donation, LedgerAccount account, decimal amount, string reason, DateTimeOffset now) => new()
    {
        RestaurantId = donation.RestaurantId,
        Account = account,
        Amount = amount,
        Reason = reason,
        RestaurantDonationId = donation.Id,
        CreatedAt = now
    };
}
