using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Admin;

// A refund of the order as the administrator sees it. NeedsAdmin = Paymob refused it too many times: retry it by hand.
public class AdminRefundResponse
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public RefundStatus Status { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
