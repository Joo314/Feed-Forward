using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListPayoutsRequestValidator : AbstractValidator<ListPayoutsRequest>
{
    public ListPayoutsRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.RestaurantId).GreaterThan(0).When(x => x.RestaurantId.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.ProviderId).GreaterThan(0).When(x => x.ProviderId.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
