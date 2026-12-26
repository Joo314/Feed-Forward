using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Donations;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.BLL.Services;

// FR-30, BR-15: one Donation, one payment, one child order per restaurant. The meals of all the orders are reserved or
// released together (BR-05); after the payment each order goes its own way like any other order.
public class DonationService : IDonationService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IMealRepository _mealRepository;
    private readonly IAreaRepository _areaRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IOrderService _orderService;

    public DonationService(
        IOrderRepository orderRepository,
        IMealRepository mealRepository,
        IAreaRepository areaRepository,
        ISettingsRepository settingsRepository,
        IOrderService orderService)
    {
        _orderRepository = orderRepository;
        _mealRepository = mealRepository;
        _areaRepository = areaRepository;
        _settingsRepository = settingsRepository;
        _orderService = orderService;
    }

    public async Task<ServiceResult<DonationResponse>> PlaceAsync(int donorId, PlaceDonationRequest request)
    {
        var now = DateTimeOffset.UtcNow;
        var settings = await _settingsRepository.GetCurrentRecommendationAsync(now);
        if (request.Orders.Count > settings.MaxRestaurantsPerDonation)
            return ServiceResult<DonationResponse>.Invalid(ErrorCodes.OutOfRange);
        var area = await _areaRepository.GetByIdAsync(request.AreaId!.Value);
        if (area == null || !area.IsActive)
            return ServiceResult<DonationResponse>.Invalid(ErrorCodes.AreaNotAvailable);

        var mealIds = request.Orders.SelectMany(o => o.Items).Select(i => i.MealId).ToList();
        var meals = (await _mealRepository.GetByIdsAsync(mealIds)).ToDictionary(m => m.Id);
        if (meals.Count != mealIds.Count)
            return ServiceResult<DonationResponse>.Conflict(ErrorCodes.MealNotAvailable);

        var parts = new List<(int RestaurantId, List<(Meal Meal, int Quantity)> Lines)>();
        foreach (var part in request.Orders)
        {
            var lines = part.Items.Select(i => (Meal: meals[i.MealId], i.Quantity)).ToList();
            if (lines.Any(l => l.Meal.RestaurantId != part.RestaurantId))
                return ServiceResult<DonationResponse>.Invalid(ErrorCodes.MixedRestaurants);
            var problem = OrderRules.Check(lines, settings, now);
            if (problem != null)
                return ServiceResult<DonationResponse>.Conflict(problem);
            parts.Add((part.RestaurantId, lines));
        }

        // BR-02b: one gateway fee for the whole payment.
        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var quotes = parts.ToDictionary(p => p.RestaurantId, p => DeliveryQuotes.For(p.Lines[0].Meal.Restaurant, area, fees));
        var price = PricingCalculator.CalculatePlan(
            parts.Select(p => new PlanPart(p.RestaurantId, PricingCalculator.MealsTotal(p.Lines.Select(l => (l.Meal.DiscountedPrice, l.Quantity))),
                quotes[p.RestaurantId].DeliveryFee)),
            fees.PlatformPercent, fees.GatewayPercent, fees.GatewayFixed);
        if (price.TotalAmount != request.ExpectedTotal!.Value || price.TotalAmount > request.Budget!.Value)
            return ServiceResult<DonationResponse>.ConflictWith(ErrorCodes.TotalChanged, "newTotal", price.TotalAmount);

        var donation = new Donation
        {
            DonorId = donorId,
            RequestedQty = parts.Sum(p => p.Lines.Sum(l => l.Quantity)),
            Budget = request.Budget.Value,
            Total = price.TotalAmount,
            GatewayFee = price.GatewayFee,
            Status = DonationStatus.Pending,
            CreatedAt = now
        };
        foreach (var part in parts)
            donation.Orders.Add(OrderRules.Reserve(donorId, part.Lines, price.Children[part.RestaurantId], quotes[part.RestaurantId], fees, request.TrackDelivery, now));

        _orderRepository.AddDonation(donation);
        try
        {
            await _orderRepository.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone reserved one of the meals first (Meal.RowVersion): nothing was saved.
            return ServiceResult<DonationResponse>.Conflict(ErrorCodes.ConcurrencyConflict);
        }
        return ServiceResult<DonationResponse>.Success(ToResponse(donation));
    }

    public async Task<ServiceResult<DonationResponse>> GetAsync(int donorId, int donationId)
    {
        var donation = await _orderRepository.GetDonationAsync(donationId);
        return donation == null || donation.DonorId != donorId
            ? ServiceResult<DonationResponse>.NotFound()
            : ServiceResult<DonationResponse>.Success(ToResponse(donation));
    }

    public async Task<ServiceResult<DonationResponse>> CancelAsync(int donorId, int donationId)
    {
        var donation = await _orderRepository.GetDonationAsync(donationId);
        if (donation == null || donation.DonorId != donorId)
            return ServiceResult<DonationResponse>.NotFound();
        if (donation.Orders.Any(o => o.Status != OrderStatus.PendingPayment))
            return ServiceResult<DonationResponse>.Conflict(ErrorCodes.InvalidState);

        CancelUnpaid(donation, DateTimeOffset.UtcNow);
        try
        {
            await _orderRepository.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // The payment arrived at the same moment.
            return ServiceResult<DonationResponse>.Conflict(ErrorCodes.ConcurrencyConflict);
        }
        return ServiceResult<DonationResponse>.Success(ToResponse(donation));
    }

    public async Task ExpireAsync(int donationId, DateTimeOffset now)
    {
        var donation = await _orderRepository.GetDonationAsync(donationId);
        if (donation == null)
            return;
        CancelUnpaid(donation, now);
        await _orderRepository.SaveChangesAsync();
    }

    private void CancelUnpaid(Donation donation, DateTimeOffset now)
    {
        foreach (var order in donation.Orders.Where(o => o.Status == OrderStatus.PendingPayment))
        {
            _orderService.ChangeStatus(order, OrderStatus.Cancelled, now);
            _orderService.ReleaseStock(order, now);
        }
    }

    private static DonationResponse ToResponse(Donation donation) => new()
    {
        Id = donation.Id,
        Status = DonationStatuses.From(donation.Orders),
        Budget = donation.Budget,
        GatewayFee = donation.GatewayFee,
        TotalAmount = donation.Total,
        CreatedAt = donation.CreatedAt,
        Orders = donation.Orders.OrderBy(o => o.Id).Select(o => o.ToResponse()).ToList()
    };
}
