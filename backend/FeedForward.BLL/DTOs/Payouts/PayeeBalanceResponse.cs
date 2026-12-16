using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

// GET /admin/payouts/balances: what the platform owes one restaurant or provider now, and where to send it.
public class PayeeBalanceResponse
{
    public PayeeType PayeeType { get; set; }
    public int PayeeId { get; set; }
    public string PayeeName { get; set; } = string.Empty;
    public string? WalletNumber { get; set; }
    public WalletIssuer? Issuer { get; set; }
    public decimal Amount { get; set; }
    public int Points { get; set; }
    public int PayoutCount { get; set; }
}
