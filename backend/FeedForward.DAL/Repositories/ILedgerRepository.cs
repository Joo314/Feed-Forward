using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

// BR-17: balances are always the sum of the entries; entries are insert-only.
public interface ILedgerRepository
{
    Task<Dictionary<LedgerAccount, decimal>> GetBalancesAsync(int restaurantId);
    Task<PageData<RestaurantLedgerEntry>> GetEntriesPageAsync(int restaurantId, LedgerAccount? account, int page, int pageSize);
    Task<bool> HasEntryAsync(int restaurantId, LedgerAccount account, int? orderId, int? deliveryId, string reason);
    void Add(RestaurantLedgerEntry entry);
}
