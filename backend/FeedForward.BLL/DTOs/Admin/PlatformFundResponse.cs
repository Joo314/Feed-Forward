namespace FeedForward.BLL.DTOs.Admin;

// GET /admin/orders/platform-fund: money of failed, untracked orders that stayed with the platform.
public class PlatformFundResponse
{
    public int Orders { get; set; }
    public decimal Amount { get; set; }
}
