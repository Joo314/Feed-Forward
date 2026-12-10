using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

public class PayoutWalletResponse
{
    public string? WalletNumber { get; set; }
    public WalletIssuer? Issuer { get; set; }
}
