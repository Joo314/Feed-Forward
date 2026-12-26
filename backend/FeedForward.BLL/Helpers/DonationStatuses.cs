using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Helpers;

// BR-15: a split donation's status follows its child orders.
public static class DonationStatuses
{
    public static DonationStatus From(IEnumerable<Order> children)
    {
        var orders = children.ToList();
        if (orders.Any(o => o.Status == OrderStatus.PendingPayment))
            return DonationStatus.Pending;
        if (orders.All(o => o.Status == OrderStatus.Cancelled))
            return DonationStatus.Failed;
        if (orders.All(o => o.Status == OrderStatus.Refunded))
            return DonationStatus.Refunded;
        if (orders.Any(o => o.Status == OrderStatus.Refunded))
            return DonationStatus.PartiallyRefunded;
        // An untracked order that failed is over too: its money stayed with the platform.
        if (orders.All(o => o.Status == OrderStatus.Delivered || o.KeptByPlatformAt.HasValue))
            return orders.Any(o => o.Status == OrderStatus.Delivered) ? DonationStatus.Completed : DonationStatus.Failed;
        return DonationStatus.Active;
    }
}
