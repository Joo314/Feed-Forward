namespace FeedForward.DAL.Enums;

public enum OrderStatus
{
    PendingPayment,
    Paid,
    Cancelled,
    ReadyForPickup,
    Assigned,
    Reassigned,
    PickedUp,
    Delivered,
    UnderReview,
    Failed,
    Refunded
}
