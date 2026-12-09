using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListProofsRequestValidator : AbstractValidator<ListProofsRequest>
{
    public ListProofsRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.Status).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
    }
}
