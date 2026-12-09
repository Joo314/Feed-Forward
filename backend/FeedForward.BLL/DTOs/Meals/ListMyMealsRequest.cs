using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Meals;

// GET /restaurants/me/meals?status=&page=&pageSize=
public class ListMyMealsRequest : PageRequest
{
    public MealStatus? Status { get; set; }
}
