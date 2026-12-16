using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.DTOs.Settings;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Storage;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// FR-05, FR-06, FR-08. Only an approved, active restaurant lists meals; edit / withdraw only while no order uses the meal.
public class MealService : IMealService
{
    public const string ShortPickupWindowWarning = "SHORT_PICKUP_WINDOW";

    private readonly IMealRepository _mealRepository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IFileStorage _fileStorage;
    private readonly MealSettings _mealSettings;
    private readonly ILogger<MealService> _logger;

    public MealService(
        IMealRepository mealRepository,
        IRestaurantRepository restaurantRepository,
        ISettingsRepository settingsRepository,
        IFileStorage fileStorage,
        MealSettings mealSettings,
        ILogger<MealService> logger)
    {
        _mealRepository = mealRepository;
        _restaurantRepository = restaurantRepository;
        _settingsRepository = settingsRepository;
        _fileStorage = fileStorage;
        _mealSettings = mealSettings;
        _logger = logger;
    }

    public async Task<ServiceResult<MealResponse>> CreateAsync(int userId, CreateMealRequest request, FileUpload? image)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null)
            return ServiceResult<MealResponse>.NotFound();
        if (!IsWorking(restaurant))
            return ServiceResult<MealResponse>.Forbidden(ErrorCodes.AccountNotApproved);

        var upload = await UploadImageAsync(image);
        if (!upload.Succeeded)
            return ServiceResult<MealResponse>.From(upload);

        var quantity = request.Quantity!.Value;
        var meal = new Meal
        {
            RestaurantId = restaurant.Id,
            Restaurant = restaurant,
            ImageUrl = upload.Data,
            QuantityListed = quantity,
            QuantityAvailable = quantity,
            Status = MealStatus.Available,
            CreatedAt = DateTimeOffset.UtcNow
        };
        Apply(meal, request);

        _mealRepository.Add(meal);
        await _mealRepository.SaveChangesAsync();
        return ServiceResult<MealResponse>.Success(await WithWarningsAsync(meal));
    }

    public async Task<ServiceResult<MealResponse>> UpdateAsync(int userId, int mealId, UpdateMealRequest request, FileUpload? image)
    {
        var meal = await _mealRepository.GetWithRestaurantAsync(mealId);
        if (meal == null || meal.Restaurant.UserId != userId)
            return ServiceResult<MealResponse>.NotFound();
        if (!IsWorking(meal.Restaurant))
            return ServiceResult<MealResponse>.Forbidden(ErrorCodes.AccountNotApproved);
        if (meal.Status == MealStatus.Withdrawn)
            return ServiceResult<MealResponse>.Conflict(ErrorCodes.InvalidState);
        if (await _mealRepository.HasOrderItemsAsync(mealId))
            return ServiceResult<MealResponse>.Conflict(ErrorCodes.MealHasOrders);

        var upload = await UploadImageAsync(image);
        if (!upload.Succeeded)
            return ServiceResult<MealResponse>.From(upload);

        Apply(meal, request);
        meal.QuantityListed = request.Quantity!.Value;
        meal.QuantityAvailable = request.Quantity.Value;
        meal.Status = MealStatus.Available;
        if (upload.Data != null)
            meal.ImageUrl = upload.Data;

        await _mealRepository.SaveChangesAsync();
        return ServiceResult<MealResponse>.Success(await WithWarningsAsync(meal));
    }

    // FR-06: withdraw = Status Withdrawn (the row stays for history).
    public async Task<ServiceResult> WithdrawAsync(int userId, int mealId)
    {
        var meal = await _mealRepository.GetWithRestaurantAsync(mealId);
        if (meal == null || meal.Restaurant.UserId != userId)
            return ServiceResult.NotFound();
        if (meal.Status == MealStatus.Withdrawn)
            return ServiceResult.Conflict(ErrorCodes.InvalidState);
        if (await _mealRepository.HasOrderItemsAsync(mealId))
            return ServiceResult.Conflict(ErrorCodes.MealHasOrders);

        meal.Status = MealStatus.Withdrawn;
        await _mealRepository.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<PagedResult<MealResponse>>> ListMineAsync(int userId, ListMyMealsRequest request)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null)
            return ServiceResult<PagedResult<MealResponse>>.NotFound();

        var page = await _mealRepository.GetRestaurantPageAsync(restaurant.Id, request.Status, request.Page, request.PageSize);
        return ServiceResult<PagedResult<MealResponse>>.Success(PagedResult<MealResponse>.From(page, request.PageSize, m => m.ToResponse()));
    }

    public async Task<PagedResult<MealResponse>> SearchAvailableAsync(ListMealsRequest request)
    {
        // Place Order refuses a meal that ends before the lead time (PICKUP_TOO_SOON), so donors do not see it.
        var now = DateTimeOffset.UtcNow;
        var settings = await _settingsRepository.GetCurrentRecommendationAsync(now);
        var orderableUntil = now.AddMinutes(settings.MinLeadMinutes);
        var page = await _mealRepository.SearchAvailableAsync(request.Search, request.RestaurantId, orderableUntil, request.Page, request.PageSize);
        return PagedResult<MealResponse>.From(page, request.PageSize, m => m.ToResponse());
    }

    // A meal a donor cannot buy (withdrawn, other restaurant suspended) is not found.
    public async Task<ServiceResult<MealResponse>> GetAsync(int mealId)
    {
        var meal = await _mealRepository.GetWithRestaurantAsync(mealId);
        if (meal == null || meal.Status == MealStatus.Withdrawn || !IsWorking(meal.Restaurant))
            return ServiceResult<MealResponse>.NotFound();

        return ServiceResult<MealResponse>.Success(meal.ToResponse());
    }

    private static bool IsWorking(Restaurant restaurant) =>
        restaurant.ApprovalStatus == ApprovalStatus.Approved && restaurant.User.IsActive;

    private static void Apply(Meal meal, CreateMealRequest request)
    {
        meal.Name = request.Name!.Trim();
        meal.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        meal.OriginalPrice = request.OriginalPrice!.Value;
        meal.DiscountedPrice = request.DiscountedPrice!.Value;
        meal.PickupFrom = request.PickupFrom!.Value.ToUniversalTime();
        meal.PickupUntil = request.PickupUntil!.Value.ToUniversalTime();
    }

    // FR-05: a meal that ends before the 45-minute lead is saved, with a warning (not recommendable).
    private async Task<MealResponse> WithWarningsAsync(Meal meal)
    {
        var response = meal.ToResponse();
        var settings = await _settingsRepository.GetCurrentRecommendationAsync(DateTimeOffset.UtcNow);
        if (meal.PickupUntil < DateTimeOffset.UtcNow.AddMinutes(settings.MinLeadMinutes))
            response.Warnings.Add(ShortPickupWindowWarning);
        return response;
    }

    // Returns the public URL, or null when no image was sent.
    private async Task<ServiceResult<string?>> UploadImageAsync(FileUpload? image)
    {
        if (image == null)
            return ServiceResult<string?>.Success(null);

        var error = ImageFileRules.Check(image, _mealSettings.MaxImageBytes);
        if (error != null)
            return ServiceResult<string?>.Invalid(error);
        if (!_fileStorage.IsConfigured)
            return ServiceResult<string?>.Unavailable();

        try
        {
            var stored = await _fileStorage.UploadPublicImageAsync(image.Content, image.FileName, "meals");
            return ServiceResult<string?>.Success(stored.Url);
        }
        catch (InvalidImageException)
        {
            return ServiceResult<string?>.Invalid(ErrorCodes.ImageInvalid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Meal image upload failed.");
            return ServiceResult<string?>.Unavailable();
        }
    }
}
