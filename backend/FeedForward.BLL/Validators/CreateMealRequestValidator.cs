using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// BR-12 / CLASSES_SPECS Meal: name 3-100, description <= 500, 0 < discounted < original,
// quantity 1-500, PickupFrom < PickupUntil <= PickupFrom + 24 h, PickupUntil in the future.
public class CreateMealRequestValidator : AbstractValidator<CreateMealRequest>
{
    public CreateMealRequestValidator()
    {
        RuleFor(x => x.Name).ValidText(3, 100);
        RuleFor(x => x.Description).OptionalText(500);

        RuleFor(x => x.OriginalPrice).NotNull().WithErrorCode(ErrorCodes.Required)
            .GreaterThan(0).WithErrorCode(ErrorCodes.OutOfRange)
            .LessThanOrEqualTo(99_999_999.99m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.DiscountedPrice).NotNull().WithErrorCode(ErrorCodes.Required)
            .GreaterThan(0).WithErrorCode(ErrorCodes.OutOfRange)
            .Must((request, price) => request.OriginalPrice == null || price < request.OriginalPrice)
            .WithErrorCode(ErrorCodes.PriceNotBelowOriginal);
        RuleFor(x => x.OriginalPrice).Must(p => p == null || decimal.Round(p.Value, 2) == p.Value).WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.DiscountedPrice).Must(p => p == null || decimal.Round(p.Value, 2) == p.Value).WithErrorCode(ErrorCodes.InvalidValue);

        RuleFor(x => x.Quantity).NotNull().WithErrorCode(ErrorCodes.Required)
            .InclusiveBetween(1, 500).WithErrorCode(ErrorCodes.OutOfRange);

        RuleFor(x => x.PickupFrom).NotNull().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.PickupUntil).NotNull().WithErrorCode(ErrorCodes.Required)
            .Must(until => until == null || until > DateTimeOffset.UtcNow).WithErrorCode(ErrorCodes.PickupInPast)
            .Must((request, until) => request.PickupFrom == null || until == null
                                      || (until > request.PickupFrom && until <= request.PickupFrom.Value.AddHours(24)))
            .WithErrorCode(ErrorCodes.PickupWindowInvalid);
    }
}
