using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.DAL.Repositories;

public class LedgerRepository : ILedgerRepository
{
    private readonly AppDbContext _dbContext;

    public LedgerRepository(AppDbContext dbContext) => _dbContext = dbContext;

    // Includes entries staged in this request (not saved yet), so several movements in one request add up.
    public async Task<Dictionary<LedgerAccount, decimal>> GetBalancesAsync(int restaurantId)
    {
        var saved = await _dbContext.RestaurantLedgerEntries.AsNoTracking()
            .Where(e => e.RestaurantId == restaurantId)
            .GroupBy(e => e.Account)
            .Select(g => new { Account = g.Key, Total = g.Sum(e => e.Amount) })
            .ToListAsync();

        var balances = Enum.GetValues<LedgerAccount>().ToDictionary(a => a, _ => 0m);
        foreach (var row in saved)
            balances[row.Account] = row.Total;

        foreach (var staged in _dbContext.ChangeTracker.Entries<RestaurantLedgerEntry>()
                     .Where(e => e.State == EntityState.Added && e.Entity.RestaurantId == restaurantId))
            balances[staged.Entity.Account] += staged.Entity.Amount;

        return balances;
    }

    public async Task<PageData<RestaurantLedgerEntry>> GetEntriesPageAsync(int restaurantId, LedgerAccount? account, int page, int pageSize)
    {
        var query = _dbContext.RestaurantLedgerEntries.AsNoTracking().Where(e => e.RestaurantId == restaurantId);
        if (account.HasValue)
            query = query.Where(e => e.Account == account.Value);
        return await query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id).ToPageAsync(page, pageSize);
    }

    public async Task<bool> HasEntryAsync(int restaurantId, LedgerAccount account, int? orderId, int? deliveryId, string reason) =>
        await _dbContext.RestaurantLedgerEntries.AnyAsync(e => e.RestaurantId == restaurantId && e.Account == account
                                                             && e.OrderId == orderId && e.DeliveryId == deliveryId && e.Reason == reason);

    public void Add(RestaurantLedgerEntry entry) => _dbContext.RestaurantLedgerEntries.Add(entry);
}
