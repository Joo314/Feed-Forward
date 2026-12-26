using FeedForward.BLL.DTOs.Donations;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// Same limits as one order (PlaceOrderRequestValidator); one entry per restaurant, one line per meal, 1-100 meals in all.
public class PlaceDonationRequestValidator : AbstractValidator<PlaceDonationRequest>
{
    public PlaceDonationRequestValidator()
    {
        RuleFor(x => x.AreaId).NotNull().WithErrorCode(ErrorCodes.Required).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Budget).NotNull().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Budget).InclusiveBetween(1, 100000).When(x => x.Budget.HasValue).WithErrorCode(ErrorCodes.OutOfRange)
            .PrecisionScale(10, 2, true).When(x => x.Budget.HasValue).WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.ExpectedTotal).NotNull().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.ExpectedTotal).GreaterThan(0).When(x => x.ExpectedTotal.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.Orders).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Must(orders => orders.Select(o => o.RestaurantId).Distinct().Count() == orders.Count).WithErrorCode(ErrorCodes.DuplicateItem)
            .Must(orders => orders.SelectMany(o => o.Items).Select(i => i.MealId).Distinct().Count() == orders.Sum(o => o.Items.Count)).WithErrorCode(ErrorCodes.DuplicateItem)
            .Must(orders => orders.SelectMany(o => o.Items).Sum(i => (long)i.Quantity) <= 100).WithErrorCode(ErrorCodes.OutOfRange);
        RuleForEach(x => x.Orders).ChildRules(order =>
        {
            order.RuleFor(o => o.RestaurantId).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
            order.RuleFor(o => o.Items).NotEmpty().WithErrorCode(ErrorCodes.Required);
            order.RuleForEach(o => o.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.MealId).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
                item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100).WithErrorCode(ErrorCodes.OutOfRange);
            });
        });
    }
}
