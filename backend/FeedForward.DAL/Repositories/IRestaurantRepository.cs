using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IRestaurantRepository : IGenericRepository<Restaurant>
{
    Task<Restaurant?> GetByUserIdAsync(int userId);
}
