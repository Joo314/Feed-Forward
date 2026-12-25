using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Profiles;
using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Mapping;

// Manual entity → response mapping (no AutoMapper). The user must be loaded with Restaurant / DeliveryProvider.
public static class AccountMapping
{
    public static UserResponse ToUserResponse(this User user) => new()
    {
        Id = user.Id,
        Name = user.Name,
        Email = user.Email,
        Phone = user.Phone,
        Role = user.Role,
        IsEmailVerified = user.IsEmailVerified,
        IsActive = user.IsActive,
        ApprovalStatus = user.Restaurant?.ApprovalStatus ?? user.DeliveryProvider?.ApprovalStatus,
        CreatedAt = user.CreatedAt
    };

    public static AccountResponse ToAccountResponse(this User user) => new()
    {
        UserId = user.Id,
        Name = user.Name,
        Email = user.Email,
        Phone = user.Phone,
        Role = user.Role,
        IsActive = user.IsActive,
        IsEmailVerified = user.IsEmailVerified,
        ApprovalStatus = user.Restaurant?.ApprovalStatus ?? user.DeliveryProvider?.ApprovalStatus,
        ReviewNote = user.Restaurant?.ReviewNote ?? user.DeliveryProvider?.ReviewNote,
        RestaurantName = user.Restaurant?.Name,
        VehicleType = user.DeliveryProvider?.VehicleType,
        ProviderId = user.DeliveryProvider?.Id,
        IsFlagged = user.DeliveryProvider?.IsFlagged,
        CreatedAt = user.CreatedAt
    };

    public static RestaurantResponse ToResponse(this Restaurant restaurant) => new()
    {
        Id = restaurant.Id,
        Name = restaurant.Name,
        Address = restaurant.Address,
        Latitude = restaurant.Latitude,
        Longitude = restaurant.Longitude,
        Phone = restaurant.User.Phone,
        ApprovalStatus = restaurant.ApprovalStatus,
        ReviewNote = restaurant.ReviewNote
    };

    public static DeliveryProviderResponse ToResponse(this DeliveryProvider provider) => new()
    {
        Id = provider.Id,
        Name = provider.User.Name,
        Phone = provider.User.Phone,
        VehicleType = provider.VehicleType,
        LocationConsent = provider.LocationConsent,
        ApprovalStatus = provider.ApprovalStatus,
        ReviewNote = provider.ReviewNote,
        IsFlagged = provider.IsFlagged
    };
}
