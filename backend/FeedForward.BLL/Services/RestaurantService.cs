using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-04.1: a restaurant reads and edits only its own profile (found by the user id from the token, no IDOR).
public class RestaurantService : IRestaurantService
{
    private readonly IRestaurantRepository _restaurantRepository;

    public RestaurantService(IRestaurantRepository restaurantRepository) => _restaurantRepository = restaurantRepository;

    public async Task<ServiceResult<RestaurantResponse>> GetMineAsync(int userId)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        return restaurant == null
            ? ServiceResult<RestaurantResponse>.NotFound()
            : ServiceResult<RestaurantResponse>.Success(restaurant.ToResponse());
    }

    public async Task<ServiceResult<RestaurantResponse>> UpdateMineAsync(int userId, UpdateRestaurantRequest request)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null)
            return ServiceResult<RestaurantResponse>.NotFound();

        restaurant.Name = request.Name.Trim();
        restaurant.Address = request.Address.Trim();
        restaurant.Latitude = request.Latitude!.Value;
        restaurant.Longitude = request.Longitude!.Value;
        await _restaurantRepository.SaveChangesAsync();

        return ServiceResult<RestaurantResponse>.Success(restaurant.ToResponse());
    }
}
