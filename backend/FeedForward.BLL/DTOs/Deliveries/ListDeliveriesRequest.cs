using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Deliveries;

// GET /providers/me/deliveries?status=&page=&pageSize=
public class ListDeliveriesRequest : PageRequest
{
    public DeliveryStatus? Status { get; set; }
}
