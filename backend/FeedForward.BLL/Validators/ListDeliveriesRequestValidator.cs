using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListDeliveriesRequestValidator : AbstractValidator<ListDeliveriesRequest>
{
    public ListDeliveriesRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.Status).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
    }
}
