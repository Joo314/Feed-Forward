using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class PriceQuoteRequestValidator : AbstractValidator<PriceQuoteRequest>
{
    public PriceQuoteRequestValidator()
    {
        RuleFor(x => x.MealId).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.AreaId).NotNull().WithErrorCode(ErrorCodes.Required).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Quantity).NotNull().When(x => !x.Amount.HasValue).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Quantity).InclusiveBetween(1, 100).When(x => x.Quantity.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.Amount).InclusiveBetween(1, 100000).When(x => x.Amount.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
