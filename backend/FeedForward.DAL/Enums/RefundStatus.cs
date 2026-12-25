namespace FeedForward.DAL.Enums;

public enum RefundStatus
{
    Pending,
    Succeeded,
    Failed,
    // Paymob refused the refund too many times: the timer stops and an administrator retries it by hand.
    NeedsAdmin
}
