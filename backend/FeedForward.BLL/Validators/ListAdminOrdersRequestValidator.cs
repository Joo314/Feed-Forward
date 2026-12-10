using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListAdminOrdersRequestValidator : AbstractValidator<ListAdminOrdersRequest>
{
    public ListAdminOrdersRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.RestaurantId).GreaterThan(0).When(x => x.RestaurantId.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From.HasValue && x.To.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
