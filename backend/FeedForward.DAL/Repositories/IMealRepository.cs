using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;

namespace FeedForward.DAL.Repositories;

public interface IMealRepository : IGenericRepository<Meal>
{
    Task<Meal?> GetWithRestaurantAsync(int mealId);
    Task<List<Meal>> GetByIdsAsync(IReadOnlyCollection<int> mealIds);
    Task<bool> HasOrderItemsAsync(int mealId);
    Task<PageData<Meal>> SearchAvailableAsync(string? search, int? restaurantId, DateTimeOffset pickupEndsAfter, int page, int pageSize);
    Task<PageData<Meal>> GetRestaurantPageAsync(int restaurantId, MealStatus? status, int page, int pageSize);
    Task<List<Meal>> GetPastPickupAsync(DateTimeOffset now);
}
