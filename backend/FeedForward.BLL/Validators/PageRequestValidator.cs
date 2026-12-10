using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class PageRequestValidator : AbstractValidator<PageRequest>
{
    public PageRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
