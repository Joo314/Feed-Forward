using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class PlaceRestaurantOrderRequestValidator : AbstractValidator<PlaceRestaurantOrderRequest>
{
    public PlaceRestaurantOrderRequestValidator()
    {
        RuleFor(x => x.Source).NotNull().WithErrorCode(ErrorCodes.Required)
            .Must(s => s is null or OrderSource.RestaurantCredit or OrderSource.RestaurantSurplus).WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.AreaId).GreaterThan(0).When(x => x.AreaId.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.Items).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Must(items => items.Select(i => i.MealId).Distinct().Count() == items.Count).WithErrorCode(ErrorCodes.DuplicateItem)
            .Must(items => items.Sum(i => (long)i.Quantity) <= 100).WithErrorCode(ErrorCodes.OutOfRange);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.MealId).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
            item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100).WithErrorCode(ErrorCodes.OutOfRange);
        });
    }
}
