namespace FeedForward.BLL.DTOs.Orders;

// One step of the order's life, e.g. { "event": "PickedUp", "at": "..." }.
public class OrderTimelineEntry
{
    public string Event { get; set; } = string.Empty;
    public DateTimeOffset At { get; set; }
}
