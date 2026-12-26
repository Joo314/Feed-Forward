using FeedForward.DAL.Entities;

namespace FeedForward.BLL.Helpers;

// Meals of one restaurant that can be collected together.
public class OfferLines
{
    public OfferLines(int restaurantId, IReadOnlyList<(Meal Meal, int Quantity)> lines, DateTimeOffset now)
    {
        RestaurantId = restaurantId;
        Lines = lines;
        MealsCount = lines.Sum(l => l.Quantity);
        MealsTotal = PricingCalculator.MealsTotal(lines.Select(l => (l.Meal.DiscountedPrice, l.Quantity)));
        var opens = lines.Max(l => l.Meal.PickupFrom);
        PickupFrom = opens > now ? opens : now;
        PickupUntil = lines.Min(l => l.Meal.PickupUntil);
    }

    public int RestaurantId { get; }
    public IReadOnlyList<(Meal Meal, int Quantity)> Lines { get; }
    public int MealsCount { get; }
    public decimal MealsTotal { get; }
    public DateTimeOffset PickupFrom { get; }
    public DateTimeOffset PickupUntil { get; }
}
