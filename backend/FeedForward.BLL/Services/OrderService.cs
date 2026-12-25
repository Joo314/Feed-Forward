using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FeedForward.BLL.Services;

// Pricing (BR-02 / BR-03), reservation (BR-05) and the order state machine (SRS §4). FR-07, FR-10.1, FR-10.3, FR-11, FR-12, FR-14.
public class OrderService : IOrderService
{
    // SRS §4: allowed transitions. Reassigned → Reassigned is T8 (another offer round).
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Transitions = new()
    {
        [OrderStatus.PendingPayment] = new[] { OrderStatus.Paid, OrderStatus.Cancelled },
        [OrderStatus.Paid] = new[] { OrderStatus.ReadyForPickup, OrderStatus.Failed },
        [OrderStatus.ReadyForPickup] = new[] { OrderStatus.Assigned, OrderStatus.Reassigned },
        [OrderStatus.Reassigned] = new[] { OrderStatus.Assigned, OrderStatus.Reassigned, OrderStatus.Failed },
        [OrderStatus.Assigned] = new[] { OrderStatus.Reassigned, OrderStatus.PickedUp },
        [OrderStatus.PickedUp] = new[] { OrderStatus.Delivered, OrderStatus.Failed },
        [OrderStatus.Delivered] = new[] { OrderStatus.UnderReview, OrderStatus.Failed },
        [OrderStatus.UnderReview] = new[] { OrderStatus.Delivered, OrderStatus.Failed },
        [OrderStatus.Failed] = new[] { OrderStatus.Refunded },
        [OrderStatus.Cancelled] = Array.Empty<OrderStatus>(),
        [OrderStatus.Refunded] = Array.Empty<OrderStatus>()
    };

    private static readonly OrderStatus[] ProviderVisibleStatuses =
        { OrderStatus.Assigned, OrderStatus.PickedUp, OrderStatus.Delivered, OrderStatus.UnderReview };

    // Same limit as PlaceOrderRequestValidator.
    private const int MaxMealsPerOrder = 100;

    private readonly IOrderRepository _orderRepository;
    private readonly IMealRepository _mealRepository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IHandoverProofRepository _proofRepository;
    private readonly IOfferService _offerService;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly ILedgerService _ledgerService;
    private readonly IAreaRepository _areaRepository;

    public OrderService(
        IOrderRepository orderRepository,
        IMealRepository mealRepository,
        IRestaurantRepository restaurantRepository,
        ISettingsRepository settingsRepository,
        IHandoverProofRepository proofRepository,
        IOfferService offerService,
        ILedgerRepository ledgerRepository,
        ILedgerService ledgerService,
        IAreaRepository areaRepository)
    {
        _orderRepository = orderRepository;
        _mealRepository = mealRepository;
        _restaurantRepository = restaurantRepository;
        _settingsRepository = settingsRepository;
        _proofRepository = proofRepository;
        _offerService = offerService;
        _ledgerRepository = ledgerRepository;
        _ledgerService = ledgerService;
        _areaRepository = areaRepository;
    }

    // FR-10.1 / T0: re-check stock, 45-min lead and 15-min common window, price with the current fees (snapshot, BR-03),
    // reserve the meals in the same save (BR-05). ExpectedTotal different → 409 TOTAL_CHANGED with the new breakdown (FR-11).
    public async Task<ServiceResult<OrderResponse>> PlaceAsync(int donorId, PlaceOrderRequest request)
    {
        var now = DateTimeOffset.UtcNow;
        var mealIds = request.Items.Select(i => i.MealId).ToList();
        var meals = await _mealRepository.GetByIdsAsync(mealIds);

        if (meals.Count != mealIds.Count)
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.MealNotAvailable);
        if (meals.Any(m => m.RestaurantId != request.RestaurantId))
            return ServiceResult<OrderResponse>.Invalid(ErrorCodes.MixedRestaurants);

        var restaurant = meals[0].Restaurant;
        if (restaurant.ApprovalStatus != ApprovalStatus.Approved || !restaurant.User.IsActive)
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.MealNotAvailable);

        var lines = request.Items.Select(i => (Meal: meals.Single(m => m.Id == i.MealId), i.Quantity)).ToList();
        if (lines.Any(l => l.Meal.Status is not (MealStatus.Available or MealStatus.SoldOut) || l.Meal.PickupUntil <= now))
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.MealNotAvailable);
        if (lines.Any(l => l.Quantity > l.Meal.QuantityAvailable))
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.OutOfStock);

        var recommendation = await _settingsRepository.GetCurrentRecommendationAsync(now);
        if (lines.Any(l => l.Meal.PickupUntil < now.AddMinutes(recommendation.MinLeadMinutes)))
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.PickupTooSoon);

        var commonStart = lines.Max(l => l.Meal.PickupFrom);
        var commonEnd = lines.Min(l => l.Meal.PickupUntil);
        if ((commonEnd - commonStart).TotalMinutes < recommendation.MinOverlapMinutes)
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.NoCommonPickupWindow);

        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var delivery = await DeliveryQuoteAsync(restaurant, request.AreaId, fees);
        if (delivery == null)
            return ServiceResult<OrderResponse>.Invalid(ErrorCodes.AreaNotAvailable);
        var mealsTotal = PricingCalculator.MealsTotal(lines.Select(l => (l.Meal.DiscountedPrice, l.Quantity)));
        var price = PricingCalculator.CalculateWithDeliveryShare(mealsTotal, delivery.DeliveryFee, fees.PlatformPercent, fees.GatewayPercent, fees.GatewayFixed);

        if (request.ExpectedTotal.HasValue && request.ExpectedTotal.Value != price.TotalAmount)
            return ServiceResult<OrderResponse>.ConflictWith(ErrorCodes.TotalChanged, "newBreakdown", ToResponse(price, delivery));

        if (request.RecommendationEventId.HasValue
            && !await _settingsRepository.RecommendationEventMatchesAsync(request.RecommendationEventId.Value, donorId, request.RestaurantId))
            return ServiceResult<OrderResponse>.Invalid(ErrorCodes.RecommendationInvalid);

        var order = new Order
        {
            DonorId = donorId,
            RestaurantId = restaurant.Id,
            Restaurant = restaurant,
            Source = OrderSource.DonorPurchase,
            Status = OrderStatus.PendingPayment,
            MealsTotal = price.MealsTotal,
            DeliveryPercent = fees.DeliveryPercent,
            PlatformPercent = fees.PlatformPercent,
            GatewayPercent = fees.GatewayPercent,
            GatewayFixed = fees.GatewayFixed,
            DeliveryShare = price.DeliveryShare,
            DropoffAreaId = delivery.AreaId,
            DistanceKm = delivery.DistanceKm,
            DeliveryPoints = delivery.DeliveryPoints,
            PointValue = delivery.PointValue,
            PlatformShare = price.PlatformShare,
            GatewayFee = price.GatewayFee,
            TotalAmount = price.TotalAmount,
            TrackDelivery = request.TrackDelivery,
            AttemptCount = 0,
            StatusChangedAt = now,
            CreatedAt = now
        };

        foreach (var (meal, quantity) in lines)
        {
            order.OrderItems.Add(new OrderItem { MealId = meal.Id, Meal = meal, Quantity = quantity, UnitPrice = meal.DiscountedPrice });
            meal.QuantityAvailable -= quantity;
            if (meal.QuantityAvailable == 0)
                meal.Status = MealStatus.SoldOut;
        }

        _orderRepository.Add(order);
        try
        {
            await _orderRepository.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another order reserved the same meal first (Meal.RowVersion): nothing was saved.
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.ConcurrencyConflict);
        }

        var response = order.ToResponse();
        response.PaymentExpiresAt = now.AddMinutes(fees.PaymentTimeoutMin);
        return ServiceResult<OrderResponse>.Success(response);
    }

    // FR-34 / BR-18 / T22: meals the restaurant sends itself, from its meal credit or its own surplus. Starts Paid.
    // No platform share and no gateway fee; the provider's DeliveryShare is paid from the delivery fund (BR-17, BR-21).
    public async Task<ServiceResult<OrderResponse>> PlaceForRestaurantAsync(int userId, PlaceRestaurantOrderRequest request)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null || restaurant.ApprovalStatus != ApprovalStatus.Approved)
            return ServiceResult<OrderResponse>.Forbidden(ErrorCodes.AccountNotApproved);

        var now = DateTimeOffset.UtcNow;
        var mealIds = request.Items.Select(i => i.MealId).ToList();
        var meals = await _mealRepository.GetByIdsAsync(mealIds);
        if (meals.Count != mealIds.Count || meals.Any(m => m.RestaurantId != restaurant.Id))
            return ServiceResult<OrderResponse>.NotFound();

        var lines = request.Items.Select(i => (Meal: meals.Single(m => m.Id == i.MealId), i.Quantity)).ToList();
        if (lines.Any(l => l.Meal.Status is not (MealStatus.Available or MealStatus.SoldOut) || l.Meal.PickupUntil <= now))
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.MealNotAvailable);
        if (lines.Any(l => l.Quantity > l.Meal.QuantityAvailable))
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.OutOfStock);

        var recommendation = await _settingsRepository.GetCurrentRecommendationAsync(now);
        var commonStart = lines.Max(l => l.Meal.PickupFrom);
        var commonEnd = lines.Min(l => l.Meal.PickupUntil);
        if ((commonEnd - commonStart).TotalMinutes < recommendation.MinOverlapMinutes)
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.NoCommonPickupWindow);

        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var delivery = await DeliveryQuoteAsync(restaurant, request.AreaId, fees);
        if (delivery == null)
            return ServiceResult<OrderResponse>.Invalid(ErrorCodes.AreaNotAvailable);
        var mealsTotal = PricingCalculator.MealsTotal(lines.Select(l => (l.Meal.DiscountedPrice, l.Quantity)));
        var price = PricingCalculator.CalculateWithDeliveryShare(mealsTotal, delivery.DeliveryFee, 0m, 0m, 0m);
        var source = request.Source!.Value;

        if (source == OrderSource.RestaurantCredit)
        {
            var balances = await _ledgerRepository.GetBalancesAsync(restaurant.Id);
            if (balances[LedgerAccount.MealCredit] < price.MealsTotal)
                return ServiceResult<OrderResponse>.Conflict(ErrorCodes.InsufficientCredit);
        }

        var order = new Order
        {
            RestaurantId = restaurant.Id,
            Restaurant = restaurant,
            Source = source,
            Status = OrderStatus.Paid,
            MealsTotal = price.MealsTotal,
            DeliveryPercent = fees.DeliveryPercent,
            PlatformPercent = 0m,
            GatewayPercent = 0m,
            GatewayFixed = 0m,
            DeliveryShare = price.DeliveryShare,
            DropoffAreaId = delivery.AreaId,
            DistanceKm = delivery.DistanceKm,
            DeliveryPoints = delivery.DeliveryPoints,
            PointValue = delivery.PointValue,
            PlatformShare = 0m,
            GatewayFee = 0m,
            TotalAmount = price.MealsTotal + price.DeliveryShare,
            AttemptCount = 0,
            StatusChangedAt = now,
            CreatedAt = now
        };

        foreach (var (meal, quantity) in lines)
        {
            order.OrderItems.Add(new OrderItem { MealId = meal.Id, Meal = meal, Quantity = quantity, UnitPrice = meal.DiscountedPrice });
            meal.QuantityAvailable -= quantity;
            if (meal.QuantityAvailable == 0)
                meal.Status = MealStatus.SoldOut;
        }

        _orderRepository.Add(order);
        if (source == OrderSource.RestaurantCredit)
            _ledgerService.TakeCredit(order, now);
        try
        {
            await _orderRepository.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<OrderResponse>.Conflict(ErrorCodes.ConcurrencyConflict);
        }

        return ServiceResult<OrderResponse>.Success(order.ToResponse());
    }

    // FR-10.3 / T2: only an unpaid order of this donor; the meals go back on sale.
    public async Task<ServiceResult<OrderResponse>> CancelAsync(int donorId, int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null || order.DonorId != donorId)
            return ServiceResult<OrderResponse>.NotFound();

        var now = DateTimeOffset.UtcNow;
        var changed = ChangeStatus(order, OrderStatus.Cancelled, now);
        if (!changed.Succeeded)
            return ServiceResult<OrderResponse>.From(changed);

        ReleaseStock(order, now);
        await _orderRepository.SaveChangesAsync();
        return ServiceResult<OrderResponse>.Success(order.ToResponse());
    }

    // FR-12: the donor's own order, the restaurant's own order, or any order for an admin. Others → 404.
    public async Task<ServiceResult<OrderDetailsResponse>> GetAsync(int userId, UserRole role, int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        var allowed = order != null && role switch
        {
            UserRole.Donor => order.DonorId == userId,
            UserRole.Restaurant => order.Restaurant.UserId == userId,
            UserRole.Admin => true,
            _ => false
        };
        if (!allowed)
            return ServiceResult<OrderDetailsResponse>.NotFound();

        var details = OrderMapping.Fill(new OrderDetailsResponse(), order!);
        details.Timeline = Timeline(order!);

        if (ProviderVisibleStatuses.Contains(order!.Status))
        {
            var delivery = order.Deliveries
                .Where(d => d.Status is DeliveryStatus.Active or DeliveryStatus.Completed)
                .OrderByDescending(d => d.AttemptNo)
                .FirstOrDefault();
            if (delivery != null)
            {
                details.Provider = new OrderProviderResponse
                {
                    Name = delivery.Provider.User.Name,
                    // The provider's phone goes to the donor (and the admin) only, never outside for restaurant orders (BR-18).
                    Phone = role is UserRole.Donor or UserRole.Admin ? delivery.Provider.User.Phone : null
                };
            }
        }

        details.ProofAvailable = await _proofRepository.GetVisibleForOrderAsync(order.Id) != null;
        if (order.Status == OrderStatus.PendingPayment)
        {
            var fees = await _settingsRepository.GetCurrentFeesAsync(DateTimeOffset.UtcNow);
            details.PaymentExpiresAt = order.StatusChangedAt.AddMinutes(fees.PaymentTimeoutMin);
        }

        return ServiceResult<OrderDetailsResponse>.Success(details);
    }

    // FR-14: the donor's history (paged).
    public async Task<PagedResult<OrderResponse>> ListMineAsync(int donorId, ListOrdersRequest request)
    {
        var page = await _orderRepository.GetDonorPageAsync(donorId, request.Status, request.Page, request.PageSize);
        return PagedResult<OrderResponse>.From(page, request.PageSize, o => o.ToResponse());
    }

    // FR-07: the restaurant's incoming orders (paged).
    public async Task<ServiceResult<PagedResult<OrderResponse>>> ListRestaurantAsync(int userId, ListOrdersRequest request)
    {
        var restaurant = await _restaurantRepository.GetByUserIdAsync(userId);
        if (restaurant == null)
            return ServiceResult<PagedResult<OrderResponse>>.NotFound();

        var page = await _orderRepository.GetRestaurantPageAsync(restaurant.Id, request.Status, request.Page, request.PageSize);
        return ServiceResult<PagedResult<OrderResponse>>.Success(PagedResult<OrderResponse>.From(page, request.PageSize, o => o.ToResponse()));
    }

    // FR-07 / T3: the restaurant marks a paid order ready; it is offered to providers (BR-06).
    public async Task<ServiceResult<OrderResponse>> MarkReadyAsync(int userId, int orderId)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null || order.Restaurant.UserId != userId)
            return ServiceResult<OrderResponse>.NotFound();
        if (order.Restaurant.ApprovalStatus != ApprovalStatus.Approved || !order.Restaurant.User.IsActive)
            return ServiceResult<OrderResponse>.Forbidden(ErrorCodes.AccountNotApproved);

        var now = DateTimeOffset.UtcNow;
        var changed = ChangeStatus(order, OrderStatus.ReadyForPickup, now);
        if (!changed.Succeeded)
            return ServiceResult<OrderResponse>.From(changed);

        await _offerService.StartRoundAsync(order, now);
        await _orderRepository.SaveChangesAsync();
        return ServiceResult<OrderResponse>.Success(order.ToResponse());
    }

    public ServiceResult ChangeStatus(Order order, OrderStatus to, DateTimeOffset now)
    {
        if (!Transitions[order.Status].Contains(to))
            return ServiceResult.Conflict(ErrorCodes.InvalidState);

        order.Status = to;
        order.StatusChangedAt = now;
        switch (to)
        {
            case OrderStatus.Paid:
                order.PaidAt ??= now;
                break;
            case OrderStatus.ReadyForPickup:
                order.ReadyAt ??= now;
                break;
            case OrderStatus.Delivered:
                order.DeliveredAt ??= now;
                break;
        }

        return ServiceResult.Success();
    }

    public void ReleaseStock(Order order, DateTimeOffset now)
    {
        foreach (var item in order.OrderItems)
        {
            item.Meal.QuantityAvailable += item.Quantity;
            if (item.Meal.Status == MealStatus.SoldOut && item.Meal.QuantityAvailable > 0)
                item.Meal.Status = item.Meal.PickupUntil > now ? MealStatus.Available : MealStatus.Expired;
        }
    }

    // Delivery by distance: GET /orders/delivery-quote, before the donor places the order.
    public async Task<ServiceResult<DeliveryQuoteResponse>> QuoteDeliveryAsync(int restaurantId, int areaId)
    {
        var restaurant = await _restaurantRepository.GetByIdAsync(restaurantId);
        if (restaurant == null || restaurant.ApprovalStatus != ApprovalStatus.Approved)
            return ServiceResult<DeliveryQuoteResponse>.NotFound();
        var fees = await _settingsRepository.GetCurrentFeesAsync(DateTimeOffset.UtcNow);
        var quote = await DeliveryQuoteAsync(restaurant, areaId, fees);
        return quote == null
            ? ServiceResult<DeliveryQuoteResponse>.Invalid(ErrorCodes.AreaNotAvailable)
            : ServiceResult<DeliveryQuoteResponse>.Success(quote);
    }

    // GET /orders/price-quote: the full price before the order is placed, for a number of meals or for an amount.
    // For an amount, delivery, platform and gateway fees come out of it: the most meals whose total still fits.
    public async Task<ServiceResult<PriceQuoteResponse>> QuotePriceAsync(PriceQuoteRequest request)
    {
        var now = DateTimeOffset.UtcNow;
        var meal = (await _mealRepository.GetByIdsAsync(new List<int> { request.MealId })).SingleOrDefault();
        if (meal == null || meal.Restaurant.ApprovalStatus != ApprovalStatus.Approved || !meal.Restaurant.User.IsActive
            || meal.Status != MealStatus.Available || meal.PickupUntil <= now)
            return ServiceResult<PriceQuoteResponse>.Conflict(ErrorCodes.MealNotAvailable);

        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var delivery = await DeliveryQuoteAsync(meal.Restaurant, request.AreaId, fees);
        if (delivery == null)
            return ServiceResult<PriceQuoteResponse>.Invalid(ErrorCodes.AreaNotAvailable);

        PriceBreakdown PriceFor(int quantity) => PricingCalculator.CalculateWithDeliveryShare(
            meal.DiscountedPrice * quantity, delivery.DeliveryFee, fees.PlatformPercent, fees.GatewayPercent, fees.GatewayFixed);

        var quantity = Math.Min(request.Quantity ?? MaxMealsPerOrder, Math.Min(meal.QuantityAvailable, MaxMealsPerOrder));
        if (request.Amount.HasValue)
        {
            while (quantity > 0 && PriceFor(quantity).TotalAmount > request.Amount.Value)
                quantity--;
        }
        else if (quantity < request.Quantity)
        {
            return ServiceResult<PriceQuoteResponse>.Conflict(ErrorCodes.OutOfStock);
        }

        // Nothing fits the amount: Quantity = 0 and the breakdown of one meal, the smallest possible donation.
        var price = PriceFor(Math.Max(quantity, 1));
        return ServiceResult<PriceQuoteResponse>.Success(new PriceQuoteResponse
        {
            Quantity = quantity,
            Breakdown = ToResponse(price, delivery),
            Unspent = request.Amount.HasValue && quantity > 0 ? request.Amount.Value - price.TotalAmount : 0m
        });
    }

    // No area (restaurant-sent order, or an old client) → the minimum points. An unknown or inactive area → null.
    private async Task<DeliveryQuoteResponse?> DeliveryQuoteAsync(Restaurant restaurant, int? areaId, FeeSetting fees)
    {
        decimal? km = null;
        if (areaId.HasValue)
        {
            var area = await _areaRepository.GetByIdAsync(areaId.Value);
            if (area == null || !area.IsActive)
                return null;
            km = DeliveryPricing.RoadKm(restaurant.Latitude, restaurant.Longitude, area.Latitude, area.Longitude);
        }
        var points = DeliveryPricing.Points(km, fees.DeliveryBasePoints, fees.DeliveryPointsPerKm, fees.DeliveryMinPoints, fees.DeliveryMaxPoints);
        return new DeliveryQuoteResponse
        {
            RestaurantId = restaurant.Id,
            AreaId = areaId,
            DistanceKm = km,
            DeliveryPoints = points,
            PointValue = fees.PointValue,
            DeliveryFee = DeliveryPricing.Fee(points, fees.PointValue)
        };
    }

    private static PriceBreakdownResponse ToResponse(PriceBreakdown price, DeliveryQuoteResponse delivery) => new()
    {
        MealsTotal = price.MealsTotal,
        DeliveryShare = price.DeliveryShare,
        DistanceKm = delivery.DistanceKm,
        DeliveryPoints = delivery.DeliveryPoints,
        PlatformShare = price.PlatformShare,
        GatewayFee = price.GatewayFee,
        TotalAmount = price.TotalAmount
    };

    private static List<OrderTimelineEntry> Timeline(Order order)
    {
        var entries = new List<OrderTimelineEntry> { new() { Event = "Placed", At = order.CreatedAt } };
        if (order.PaidAt.HasValue)
            entries.Add(new() { Event = nameof(OrderStatus.Paid), At = order.PaidAt.Value });
        if (order.ReadyAt.HasValue)
            entries.Add(new() { Event = nameof(OrderStatus.ReadyForPickup), At = order.ReadyAt.Value });

        foreach (var delivery in order.Deliveries.OrderBy(d => d.AttemptNo))
        {
            entries.Add(new() { Event = nameof(OrderStatus.Assigned), At = delivery.AssignedAt });
            if (delivery.PickedUpAt.HasValue)
                entries.Add(new() { Event = nameof(OrderStatus.PickedUp), At = delivery.PickedUpAt.Value });
            if (delivery.DeliveredAt.HasValue)
                entries.Add(new() { Event = nameof(OrderStatus.Delivered), At = delivery.DeliveredAt.Value });
        }

        if (order.Status is OrderStatus.Cancelled or OrderStatus.Failed or OrderStatus.Refunded or OrderStatus.Reassigned or OrderStatus.UnderReview)
            entries.Add(new() { Event = order.Status.ToString(), At = order.StatusChangedAt });

        return entries.OrderBy(e => e.At).ToList();
    }
}
