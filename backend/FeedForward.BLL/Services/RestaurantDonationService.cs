using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Funds;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Payments;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

public class RestaurantDonationService : IRestaurantDonationService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly IUserRepository _userRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IPaymentGateway _gateway;
    private readonly ILogger<RestaurantDonationService> _logger;

    public RestaurantDonationService(
        IPaymentRepository paymentRepository,
        IRestaurantRepository restaurantRepository,
        IUserRepository userRepository,
        ISettingsRepository settingsRepository,
        IPaymentGateway gateway,
        ILogger<RestaurantDonationService> logger)
    {
        _paymentRepository = paymentRepository;
        _restaurantRepository = restaurantRepository;
        _userRepository = userRepository;
        _settingsRepository = settingsRepository;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<ServiceResult<RestaurantDonationResponse>> StartAsync(int donorId, int restaurantId, CreateRestaurantDonationRequest request)
    {
        var restaurant = await _restaurantRepository.GetWithUserAsync(restaurantId);
        if (restaurant == null || restaurant.ApprovalStatus != ApprovalStatus.Approved || !restaurant.User.IsActive)
            return ServiceResult<RestaurantDonationResponse>.NotFound();

        var now = DateTimeOffset.UtcNow;
        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var split = PricingCalculator.SplitDonation(request.Amount!.Value, fees.DeliveryPercent, fees.PlatformPercent, fees.GatewayPercent, fees.GatewayFixed);
        if (split.MealsAmount <= 0)
            return ServiceResult<RestaurantDonationResponse>.Invalid(ErrorCodes.AmountTooSmall);
        if (!_gateway.IsConfigured)
            return ServiceResult<RestaurantDonationResponse>.Unavailable();

        var donor = (await _userRepository.GetByIdAsync(donorId))!;
        var key = $"pay-rd-{Guid.NewGuid():N}";
        var secondsToPay = fees.PaymentTimeoutMin * 60;
        GatewayCheckout checkout;
        try
        {
            checkout = await _gateway.CreateCheckoutAsync(new GatewayCheckoutRequest(
                split.Amount, key, $"Feed Forward donation to {restaurant.Name}", donor.Name, donor.Email, donor.Phone, secondsToPay));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Payment page could not be created for a donation to restaurant {RestaurantId}.", restaurantId);
            return ServiceResult<RestaurantDonationResponse>.Unavailable();
        }

        var donation = new RestaurantDonation
        {
            DonorId = donorId,
            RestaurantId = restaurant.Id,
            Amount = split.Amount,
            DeliveryAmount = split.DeliveryAmount,
            PlatformAmount = split.PlatformAmount,
            GatewayFee = split.GatewayFee,
            MealsAmount = split.MealsAmount,
            Status = PaymentStatus.Pending,
            CreatedAt = now
        };
        _paymentRepository.AddRestaurantDonation(donation);
        _paymentRepository.Add(new Payment
        {
            RestaurantDonation = donation,
            Amount = split.Amount,
            GatewayFee = split.GatewayFee,
            Status = PaymentStatus.Pending,
            GatewayOrderId = checkout.GatewayOrderId,
            IdempotencyKey = key,
            CreatedAt = now
        });
        await _paymentRepository.SaveChangesAsync();

        return ServiceResult<RestaurantDonationResponse>.Success(new RestaurantDonationResponse
        {
            Id = donation.Id,
            RestaurantId = restaurant.Id,
            RestaurantName = restaurant.Name,
            Amount = donation.Amount,
            DeliveryAmount = donation.DeliveryAmount,
            PlatformAmount = donation.PlatformAmount,
            GatewayFee = donation.GatewayFee,
            MealsAmount = donation.MealsAmount,
            Status = donation.Status,
            PaymentUrl = checkout.PaymentUrl,
            ExpiresAt = now.AddSeconds(secondsToPay)
        });
    }
}
