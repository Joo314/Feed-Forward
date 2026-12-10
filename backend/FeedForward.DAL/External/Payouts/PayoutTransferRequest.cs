using FeedForward.DAL.Enums;

namespace FeedForward.DAL.External.Payouts;

// Reference = the payout's IdempotencyKey (sent as client_reference_id).
public record PayoutTransferRequest(string Reference, decimal Amount, WalletIssuer Issuer, string WalletNumber, string FullName);
