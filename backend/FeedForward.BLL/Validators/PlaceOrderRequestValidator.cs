using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// CLASSES_SPECS Order (PlaceOrder): RestaurantId > 0 · items 1..n, MealId > 0, Quantity 1-100, one line per meal ·
// total meals 1-100 · optional ExpectedTotal > 0 · optional RecommendationEventId > 0.
public class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator()
    {
        RuleFor(x => x.RestaurantId).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.AreaId).NotNull().WithErrorCode(ErrorCodes.Required).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Items).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Must(items => items.Select(i => i.MealId).Distinct().Count() == items.Count).WithErrorCode(ErrorCodes.DuplicateItem)
            .Must(items => items.Sum(i => (long)i.Quantity) <= 100).WithErrorCode(ErrorCodes.OutOfRange);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.MealId).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
            item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100).WithErrorCode(ErrorCodes.OutOfRange);
        });
        RuleFor(x => x.ExpectedTotal).GreaterThan(0).When(x => x.ExpectedTotal.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.RecommendationEventId).GreaterThan(0).When(x => x.RecommendationEventId.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
