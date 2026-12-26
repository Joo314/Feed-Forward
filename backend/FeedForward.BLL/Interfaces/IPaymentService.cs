using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Payments;

namespace FeedForward.BLL.Interfaces;

public interface IPaymentService
{
    // FR-10.2: opens the Paymob payment page for an unpaid order of this donor.
    Task<ServiceResult<PaymentStartResponse>> StartAsync(int donorId, int orderId);

    // FR-30: one payment page for all the orders of a split donation.
    Task<ServiceResult<PaymentStartResponse>> StartDonationAsync(int donorId, int donationId);

    // FR-10.2 / T1: the Paymob webhook. HMAC first; each transaction processed once.
    Task<ServiceResult<WebhookOutcome>> HandleWebhookAsync(string body, string? hmac);

    // BR-08 / T19: refunds everything the donor paid for a Failed order (gateway fee included). Safe to call again.
    // now: the timer's clock (defaults to the current time); used to space out retries after an outage.
    Task<ServiceResult> RefundOrderAsync(int orderId, DateTimeOffset? now = null);
    Task<ServiceResult> RetryRefundAsync(int orderId);
}
