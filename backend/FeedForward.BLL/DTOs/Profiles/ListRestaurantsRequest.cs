using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.DTOs.Profiles;

// GET /restaurants?search= : approved restaurants a donor can donate to (FR-32).
public class ListRestaurantsRequest : PageRequest
{
    public string? Search { get; set; }
}
