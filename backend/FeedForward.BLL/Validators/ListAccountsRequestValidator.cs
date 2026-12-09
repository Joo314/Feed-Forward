using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListAccountsRequestValidator : AbstractValidator<ListAccountsRequest>
{
    public ListAccountsRequestValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.Role).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.Status).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.Search).OptionalText(100);
    }
}
