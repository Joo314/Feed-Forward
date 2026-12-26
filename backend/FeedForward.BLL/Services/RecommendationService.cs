using System.Text.Json;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;
using FeedForward.DAL.Repositories;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// FR-09 / BR-13 (offers of one restaurant) and FR-29 / BR-15 (one donation across restaurants). The AI proposes; every
// price here comes from PricingCalculator, and an AI answer that cannot be ordered at that price is not shown (BR-19).
public class RecommendationService : IRecommendationService
{
    // Limits of the AI contract for /donations/optimize; the soonest pickup deadlines come first.
    private const int MaxMeals = 2000;
    private const int MaxRestaurants = 500;
    private const int FairnessDays = 7;

    private readonly IMealRepository _mealRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IAreaRepository _areaRepository;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IGenericRepository<RecommendationRequest> _requestRepository;
    private readonly IModelVersionService _modelVersionService;
    private readonly IAiRecommendationClient _recommendationClient;
    private readonly IAiOptimizationClient _optimizationClient;
    private readonly ILogger<RecommendationService> _logger;

    public RecommendationService(
        IMealRepository mealRepository,
        IOrderRepository orderRepository,
        IAreaRepository areaRepository,
        ISettingsRepository settingsRepository,
        IGenericRepository<RecommendationRequest> requestRepository,
        IModelVersionService modelVersionService,
        IAiRecommendationClient recommendationClient,
        IAiOptimizationClient optimizationClient,
        ILogger<RecommendationService> logger)
    {
        _mealRepository = mealRepository;
        _orderRepository = orderRepository;
        _areaRepository = areaRepository;
        _settingsRepository = settingsRepository;
        _requestRepository = requestRepository;
        _modelVersionService = modelVersionService;
        _recommendationClient = recommendationClient;
        _optimizationClient = optimizationClient;
        _logger = logger;
    }

    public async Task<ServiceResult<RecommendationsResponse>> RecommendAsync(int donorId, GetRecommendationsRequest request)
    {
        var search = await LoadAsync(request);
        return search == null
            ? ServiceResult<RecommendationsResponse>.Invalid(ErrorCodes.AreaNotAvailable)
            : ServiceResult<RecommendationsResponse>.Success(await RecommendAsync(donorId, search, askAi: true));
    }

    public async Task<ServiceResult<DonationPlanResponse>> PlanAsync(int donorId, GetRecommendationsRequest request)
    {
        var search = await LoadAsync(request);
        if (search == null)
            return ServiceResult<DonationPlanResponse>.Invalid(ErrorCodes.AreaNotAvailable);

        var response = new DonationPlanResponse { RequestedMeals = search.MealsCount };
        AiPlanResult? answer = null;
        if (search.Candidates.Restaurants.Count > 0)
        {
            var settings = search.Settings;
            answer = await _optimizationClient.OptimizeAsync(new AiPlanRequest(
                Guid.NewGuid().ToString("N"), search.Now, search.Budget, search.MealsCount,
                Math.Clamp(settings.MaxRestaurantsPerDonation, 1, 10), Math.Clamp(settings.OptimizerTimeLimitMs, 100, 2500),
                search.Candidates.Restaurants.Select(r => new AiPlanRestaurant(r.Id, search.Candidates.Quotes[r.Id].DeliveryFee)).ToList(),
                search.Candidates.AiMeals(), search.Candidates.AiFees(),
                new AiPlanSettings(settings.MinLeadMinutes, settings.MinOverlapMinutes)));
        }

        if (answer != null)
        {
            response.Shortfall = answer.Shortfall;
            response.BudgetNeeded = answer.BudgetNeeded;
            if (answer.Allocations.Count > 0 && TryFillPlan(response, answer, search))
                return ServiceResult<DonationPlanResponse>.Success(response);
        }

        // BR-15: no plan → single-restaurant offers. When the optimizer is down the ranking is too, so it is not waited for.
        response.IsPartial = true;
        response.Recommendations = await RecommendAsync(donorId, search, askAi: answer != null);
        return ServiceResult<DonationPlanResponse>.Success(response);
    }

    // Null: the area does not exist or is not active.
    private async Task<Search?> LoadAsync(GetRecommendationsRequest request)
    {
        Area? area = null;
        if (request.AreaId.HasValue)
        {
            area = await _areaRepository.GetByIdAsync(request.AreaId.Value);
            if (area == null || !area.IsActive)
                return null;
        }

        var now = DateTimeOffset.UtcNow;
        var settings = await _settingsRepository.GetCurrentRecommendationAsync(now);
        var fees = await _settingsRepository.GetCurrentFeesAsync(now);
        var meals = await _mealRepository.GetCandidatesAsync(now.AddMinutes(settings.MinLeadMinutes), MaxMeals);
        var restaurants = meals.Select(m => m.RestaurantId).Distinct().Take(MaxRestaurants).ToHashSet();
        var candidates = new DonationCandidates(meals.Where(m => restaurants.Contains(m.RestaurantId)).ToList(), area, fees, settings, now);
        return new Search(request.Budget!.Value, request.MealsCount!.Value, area, settings, candidates, now);
    }

    private async Task<RecommendationsResponse> RecommendAsync(int donorId, Search search, bool askAi)
    {
        var log = new RecommendationRequest
        {
            DonorId = donorId,
            AreaId = search.Area?.Id,
            Budget = search.Budget,
            MealsCount = search.MealsCount,
            IsFallback = true,
            CreatedAt = search.Now
        };
        _requestRepository.Add(log);
        await _requestRepository.SaveChangesAsync();   // its Id is the requestId of the AI call

        var response = new RecommendationsResponse { RequestId = log.Id };
        var ranked = askAi && search.Candidates.Restaurants.Count > 0 ? await AskAiAsync(log, response, search) : null;
        if (ranked == null)
        {
            response.IsFallback = true;
            ranked = RankByTotal(response, search);
        }

        // One Shown event per offer (BR-13); its id comes back with the order.
        var events = new List<RecommendationEvent>();
        foreach (var (offer, score) in ranked)
        {
            offer.Position = events.Count + 1;
            events.Add(new RecommendationEvent
            {
                RestaurantId = offer.RestaurantId,
                ModelVersion = log.ModelVersion,
                ShownPosition = offer.Position,
                Score = score,
                FeatureSnapshot = JsonSerializer.Serialize(new
                {
                    budget = search.Budget,
                    mealsRequested = search.MealsCount,
                    mealsCount = offer.MealsCount,
                    total = offer.Breakdown.TotalAmount,
                    deliveryShare = offer.Breakdown.DeliveryShare,
                    distanceKm = offer.Breakdown.DistanceKm,
                    minutesLeft = (int)(offer.PickupUntil - search.Now).TotalMinutes
                }),
                EventType = RecommendationEventType.Shown,
                EventAt = search.Now
            });
            log.Events.Add(events[^1]);
            response.Offers.Add(offer);
        }
        await _requestRepository.SaveChangesAsync();
        for (var i = 0; i < events.Count; i++)
            response.Offers[i].RecommendationEventId = events[i].Id;
        return response;
    }

    // Null: no answer, or an answer with nothing usable.
    private async Task<List<(RecommendedOfferResponse Offer, decimal? Score)>?> AskAiAsync(RecommendationRequest log, RecommendationsResponse response, Search search)
    {
        var candidates = search.Candidates;
        var recent = await _orderRepository.CountByRestaurantAsync(candidates.Restaurants.Select(r => r.Id).ToList(), search.Now.AddDays(-FairnessDays));
        var s = search.Settings;
        var answer = await _recommendationClient.RecommendAsync(new AiRecommendationRequest(
            log.Id.ToString(), search.Now, search.Budget, search.MealsCount, search.Area?.Latitude, search.Area?.Longitude,
            candidates.Restaurants.Select(r => new AiRecommendationRestaurant(
                r.Id, r.Latitude, r.Longitude, recent.GetValueOrDefault(r.Id), candidates.Quotes[r.Id].DeliveryFee)).ToList(),
            candidates.AiMeals(), candidates.AiFees(),
            new AiRecommendationSettings(s.SwingCost, s.SwingArea, s.SwingUrgency, s.SavingsRange, s.AreaRadiusKm, s.MinLeadMinutes,
                s.MinOverlapMinutes, s.UrgencyHorizonMinutes, s.TieEpsilon, s.TopK)));
        if (answer == null)
            return null;

        var offers = new List<(RecommendedOfferResponse, decimal?)>();
        foreach (var offered in answer.Offers)
        {
            var lines = candidates.Read(offered.RestaurantId, offered.Items);
            var price = lines == null ? null : candidates.Price(lines);
            if (price == null || price.TotalAmount != offered.Total || price.TotalAmount > search.Budget || lines!.MealsCount > search.MealsCount)
            {
                _logger.LogWarning("AI offer of restaurant {RestaurantId} in request {RequestId} was dropped: AI total {AiTotal}, API total {Total}.",
                    offered.RestaurantId, log.Id, offered.Total, price?.TotalAmount);
                continue;
            }
            offers.Add((ToOffer(lines, price, search, offered.BudgetForAllMeals), Math.Round(offered.Score, 5)));
        }
        if (offers.Count == 0 && answer.Offers.Count > 0)
            return null;

        log.ModelVersion = await _modelVersionService.ResolveAsync(ModelType.Ranking, answer.ModelVersion);
        log.IsFallback = false;
        response.MinimumBudget = offers.Count == 0 ? answer.MinimumBudget : null;
        return offers;
    }

    // BR-19: all the meals first, then the lowest total.
    private static List<(RecommendedOfferResponse Offer, decimal? Score)> RankByTotal(RecommendationsResponse response, Search search)
    {
        var candidates = search.Candidates;
        var offers = new List<RecommendedOfferResponse>();
        foreach (var restaurant in candidates.Restaurants)
        {
            var lines = candidates.BestWithin(restaurant.Id, search.MealsCount, search.Budget);
            if (lines == null)
                continue;
            var all = lines.MealsCount < search.MealsCount ? candidates.BestWithin(restaurant.Id, search.MealsCount, null) : null;
            offers.Add(ToOffer(lines, candidates.Price(lines), search,
                all?.MealsCount == search.MealsCount ? candidates.Price(all).TotalAmount : null));
        }
        if (offers.Count == 0)
        {
            response.MinimumBudget = candidates.Restaurants
                .Select(r => candidates.BestWithin(r.Id, 1, null))
                .Where(o => o != null)
                .Select(o => (decimal?)candidates.Price(o!).TotalAmount)
                .Min();
        }

        return offers.OrderByDescending(o => o.MealsCount).ThenBy(o => o.Breakdown.TotalAmount).ThenBy(o => o.RestaurantId)
            .Take(search.Settings.TopK).Select(o => (o, (decimal?)null)).ToList();
    }

    private static RecommendedOfferResponse ToOffer(OfferLines lines, PriceBreakdown price, Search search, decimal? budgetForAll)
    {
        var offer = search.Candidates.Fill(new RecommendedOfferResponse(), lines, price);
        offer.IsPartial = lines.MealsCount < search.MealsCount;
        offer.BudgetForAllMeals = offer.IsPartial ? budgetForAll : null;
        offer.RemainingBudget = search.Budget - price.TotalAmount;
        return offer;
    }

    // Prices the plan again (BR-02b). False: it breaks a rule or its total is not ours.
    private bool TryFillPlan(DonationPlanResponse response, AiPlanResult answer, Search search)
    {
        var orders = answer.Allocations.Select(a => search.Candidates.Read(a.RestaurantId, a.Items)).ToList();
        var meals = orders.Sum(o => o?.MealsCount ?? 0);
        var valid = orders.All(o => o != null) && orders.Select(o => o!.RestaurantId).Distinct().Count() == orders.Count
                    && orders.Count <= search.Settings.MaxRestaurantsPerDonation && meals <= search.MealsCount;
        var price = valid ? search.Candidates.PricePlan(orders!) : null;
        if (price == null || price.TotalAmount != answer.Total || price.TotalAmount > search.Budget)
        {
            _logger.LogWarning("AI donation plan was dropped: AI total {AiTotal}, API total {Total}.", answer.Total, price?.TotalAmount);
            return false;
        }

        response.MealsCount = meals;
        response.IsPartial = meals < search.MealsCount;
        response.Orders = orders.Select(o => search.Candidates.Fill(new OfferResponse(), o!, price.Children[o!.RestaurantId])).ToList();
        response.Subtotal = price.Subtotal;
        response.GatewayFee = price.GatewayFee;
        response.TotalAmount = price.TotalAmount;
        response.RemainingBudget = search.Budget - price.TotalAmount;
        return true;
    }

    private sealed record Search(decimal Budget, int MealsCount, Area? Area, RecommendationSetting Settings, DonationCandidates Candidates, DateTimeOffset Now);
}
