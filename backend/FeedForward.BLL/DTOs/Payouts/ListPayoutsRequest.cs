using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

// GET /admin/payouts?payeeType=&status=&restaurantId=&providerId= (FR-22.2).
public class ListPayoutsRequest : PageRequest
{
    public PayeeType? PayeeType { get; set; }
    public PayoutStatus? Status { get; set; }
    public int? RestaurantId { get; set; }
    public int? ProviderId { get; set; }
}
