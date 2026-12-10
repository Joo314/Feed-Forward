using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.DTOs.Funds;

// GET /restaurants/me/ledger (FR-33): balances are always the sum of the entries (BR-17).
public class LedgerResponse
{
    public decimal DeliveryFund { get; set; }
    public decimal MealCredit { get; set; }
    public decimal Advance { get; set; }
    public PagedResult<LedgerEntryResponse> Entries { get; set; } = new();
}
