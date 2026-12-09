using FeedForward.BLL.DTOs.Common;

namespace FeedForward.BLL.DTOs.Meals;

// GET /meals?search=&restaurantId=&page=&pageSize=
public class ListMealsRequest : PageRequest
{
    public string? Search { get; set; }
    public int? RestaurantId { get; set; }
}
