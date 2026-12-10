using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.DTOs.Payouts;

// GET /providers/me/earnings and /restaurants/me/payouts (FR-18): totals and the payouts page.
public class EarningsResponse
{
    public decimal SentTotal { get; set; }
    public decimal PendingTotal { get; set; }
    public bool HasWallet { get; set; }
    public PagedResult<PayoutResponse> Payouts { get; set; } = new();
}
