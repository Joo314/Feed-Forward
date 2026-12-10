using FeedForward.BLL.DTOs.Orders;

namespace FeedForward.BLL.DTOs.Admin;

// GET /admin/orders?status=&restaurantId=&from=&to= (FR-22.1).
public class ListAdminOrdersRequest : ListOrdersRequest
{
    public int? RestaurantId { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
