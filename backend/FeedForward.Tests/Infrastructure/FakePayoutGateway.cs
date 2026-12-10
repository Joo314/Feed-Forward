using FeedForward.DAL.External.Payouts;

namespace FeedForward.Tests.Infrastructure;

// Test double for Paymob Payouts: records every transfer; NextState decides the answer.
public class FakePayoutGateway : IPayoutGateway
{
    public bool IsConfigured { get; set; } = true;
    public PayoutTransferState NextState { get; set; } = PayoutTransferState.Sent;
    public List<PayoutTransferRequest> Sent { get; } = new();
    public Dictionary<string, PayoutTransferResult> Known { get; } = new();

    public Task<PayoutTransferResult> SendAsync(PayoutTransferRequest request, CancellationToken cancellationToken = default)
    {
        Sent.Add(request);
        var result = new PayoutTransferResult(NextState, $"tx-{Sent.Count}", NextState == PayoutTransferState.Failed ? "failed:500" : null);
        Known[request.Reference] = result;
        return Task.FromResult(result);
    }

    public Task<PayoutTransferResult?> InquireAsync(string reference, CancellationToken cancellationToken = default) =>
        Task.FromResult(Known.TryGetValue(reference, out var result) ? result : null);
}
