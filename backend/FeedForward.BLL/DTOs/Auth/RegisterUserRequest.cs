using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Auth;

// FR-01.1: one-step registration for every role.
public class RegisterUserRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public UserRole? Role { get; set; }

    // Admin only: the secret admin registration code.
    public string? AdminCode { get; set; }

    // Restaurant only.
    public string? RestaurantName { get; set; }
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    // DeliveryProvider only.
    public VehicleType? VehicleType { get; set; }
    public bool? LocationConsent { get; set; }
}
