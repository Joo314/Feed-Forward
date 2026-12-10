using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.DTOs.Admin;

public class ListAreasRequest : PageRequest
{
    public bool? IsActive { get; set; }
}
