using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.DAL.Entities;
using FeedForward.DAL.External.Ai;

namespace FeedForward.BLL.Helpers;

// The meals one request may use, with each restaurant's delivery fee and the settings in effect. It writes what the AI is
// asked, checks what the AI answers (BR-19) and builds the rule-based offers.
public class DonationCandidates
{
    private readonly Dictionary<int, Meal> _meals;
    private readonly FeeSetting _fees;
    private readonly RecommendationSetting _settings;
    private readonly DateTimeOffset _now;

    public DonationCandidates(IReadOnlyCollection<Meal> meals, Area? area, FeeSetting fees, RecommendationSetting settings, DateTimeOffset now)
    {
        _meals = meals.ToDictionary(m => m.Id);
        _fees = fees;
        _settings = settings;
        _now = now;
        Restaurants = meals.GroupBy(m => m.RestaurantId).Select(g => g.First().Restaurant).OrderBy(r => r.Id).ToList();
        Quotes = Restaurants.ToDictionary(r => r.Id, r => DeliveryQuotes.For(r, area, fees));
    }

    public IReadOnlyList<Restaurant> Restaurants { get; }
    public IReadOnlyDictionary<int, DeliveryQuoteResponse> Quotes { get; }

    public List<AiMeal> AiMeals() =>
        _meals.Values.Select(m => new AiMeal(m.Id, m.RestaurantId, m.DiscountedPrice, m.QuantityAvailable, m.PickupFrom, m.PickupUntil)).ToList();

    public AiFees AiFees() => new(0m, _fees.PlatformPercent, _fees.GatewayPercent, _fees.GatewayFixed);

    // The AI's meals as order lines, or null when they cannot be ordered: unknown or repeated meal, another restaurant,
    // more than the stock, a pickup too soon or no common window. Same rules as placing the order (FR-10.1).
    public OfferLines? Read(int restaurantId, IReadOnlyList<AiItem> items)
    {
        if (items.Select(i => i.MealId).Distinct().Count() != items.Count)
            return null;
        var lines = new List<(Meal Meal, int Quantity)>();
        foreach (var item in items)
        {
            if (!_meals.TryGetValue(item.MealId, out var meal) || meal.RestaurantId != restaurantId
                || item.Quantity < 1 || item.Quantity > meal.QuantityAvailable || !HasLead(meal))
                return null;
            lines.Add((meal, item.Quantity));
        }
        var offer = new OfferLines(restaurantId, lines, _now);
        return offer.PickupUntil - offer.PickupFrom < Overlap ? null : offer;
    }

    public PriceBreakdown Price(OfferLines offer) => PriceOf(offer.RestaurantId, offer.MealsTotal);

    public PlanPrice PricePlan(IEnumerable<OfferLines> offers) => PricingCalculator.CalculatePlan(
        offers.Select(o => new PlanPart(o.RestaurantId, o.MealsTotal, Quotes[o.RestaurantId].DeliveryFee)),
        _fees.PlatformPercent, _fees.GatewayPercent, _fees.GatewayFixed);

    // BR-19: per restaurant, the most meals (up to mealsCount) the budget buys in one pickup, then the lowest total.
    public OfferLines? BestWithin(int restaurantId, int mealsCount, decimal? budget)
    {
        var own = _meals.Values.Where(m => m.RestaurantId == restaurantId && HasLead(m)).ToList();
        OfferLines? best = null;
        // Meals that share a window are all open from the latest opening time among them, so only those times are tried.
        foreach (var start in own.Select(m => Later(m.PickupFrom, _now)).Distinct())
        {
            var lines = new List<(Meal Meal, int Quantity)>();
            var count = 0;
            var total = 0m;
            foreach (var meal in own.Where(m => m.PickupFrom <= start && m.PickupUntil >= start + Overlap)
                         .OrderBy(m => m.DiscountedPrice).ThenBy(m => m.PickupUntil).ThenBy(m => m.Id))
            {
                var quantity = Math.Min(meal.QuantityAvailable, mealsCount - count);
                while (budget.HasValue && quantity > 0 && PriceOf(restaurantId, total + meal.DiscountedPrice * quantity).TotalAmount > budget.Value)
                    quantity--;
                if (quantity == 0)
                    break;   // the next meals cost at least as much
                lines.Add((meal, quantity));
                count += quantity;
                total += meal.DiscountedPrice * quantity;
            }
            if (count > 0 && (best == null || count > best.MealsCount || (count == best.MealsCount && total < best.MealsTotal)))
                best = new OfferLines(restaurantId, lines, _now);
        }
        return best;
    }

    public T Fill<T>(T response, OfferLines offer, PriceBreakdown price) where T : OfferResponse
    {
        var quote = Quotes[offer.RestaurantId];
        response.RestaurantId = offer.RestaurantId;
        response.RestaurantName = offer.Lines[0].Meal.Restaurant.Name;
        response.Items = offer.Lines.Select(l => new OfferItemResponse
        {
            MealId = l.Meal.Id,
            Name = l.Meal.Name,
            ImageUrl = l.Meal.ImageUrl,
            UnitPrice = l.Meal.DiscountedPrice,
            Quantity = l.Quantity
        }).ToList();
        response.MealsCount = offer.MealsCount;
        response.PickupFrom = offer.PickupFrom;
        response.PickupUntil = offer.PickupUntil;
        response.Breakdown = new PriceBreakdownResponse
        {
            MealsTotal = price.MealsTotal,
            DeliveryShare = price.DeliveryShare,
            DistanceKm = quote.DistanceKm,
            DeliveryPoints = quote.DeliveryPoints,
            PlatformShare = price.PlatformShare,
            GatewayFee = price.GatewayFee,
            TotalAmount = price.TotalAmount
        };
        return response;
    }

    private TimeSpan Overlap => TimeSpan.FromMinutes(_settings.MinOverlapMinutes);

    private bool HasLead(Meal meal) => meal.PickupUntil >= _now.AddMinutes(_settings.MinLeadMinutes);

    private PriceBreakdown PriceOf(int restaurantId, decimal mealsTotal) => PricingCalculator.CalculateWithDeliveryShare(
        mealsTotal, Quotes[restaurantId].DeliveryFee, _fees.PlatformPercent, _fees.GatewayPercent, _fees.GatewayFixed);

    private static DateTimeOffset Later(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}
