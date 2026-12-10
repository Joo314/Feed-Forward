using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Orders;

// GET /orders (donor history, FR-14) and GET /restaurants/me/orders (FR-07): ?status=&page=&pageSize=
public class ListOrdersRequest : PageRequest
{
    public OrderStatus? Status { get; set; }
}
