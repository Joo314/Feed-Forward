namespace FeedForward.DAL.External.Payouts;

// BR-21: sends money from the platform's Paymob Payouts budget to a mobile wallet.
public interface IPayoutGateway
{
    bool IsConfigured { get; }

    Task<PayoutTransferResult> SendAsync(PayoutTransferRequest request, CancellationToken cancellationToken = default);

    // Status of an earlier transfer by its reference (wallet transfers have no callback; we ask).
    // Null when Paymob does not know the reference.
    Task<PayoutTransferResult?> InquireAsync(string reference, CancellationToken cancellationToken = default);
}
