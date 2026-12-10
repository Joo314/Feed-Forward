using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Meals;

namespace FeedForward.BLL.Interfaces;

public interface IMealService
{
    Task<ServiceResult<MealResponse>> CreateAsync(int userId, CreateMealRequest request, FileUpload? image);
    Task<ServiceResult<MealResponse>> UpdateAsync(int userId, int mealId, UpdateMealRequest request, FileUpload? image);
    Task<ServiceResult> WithdrawAsync(int userId, int mealId);
    Task<ServiceResult<PagedResult<MealResponse>>> ListMineAsync(int userId, ListMyMealsRequest request);
    Task<PagedResult<MealResponse>> SearchAvailableAsync(ListMealsRequest request);
    Task<ServiceResult<MealResponse>> GetAsync(int mealId);
}
