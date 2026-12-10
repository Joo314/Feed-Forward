using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

// PUT /restaurants/me/payout-wallet and /providers/me/payout-wallet (BR-21).
public class UpdatePayoutWalletRequest
{
    public string? WalletNumber { get; set; }
    public WalletIssuer? Issuer { get; set; }
}
