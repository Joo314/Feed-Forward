using FeedForward.BLL.DTOs.Orders;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListOrdersRequestValidator : AbstractValidator<ListOrdersRequest>
{
    public ListOrdersRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.Status).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
    }
}
