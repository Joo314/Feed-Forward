using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class UpdateProviderFlagRequestValidator : AbstractValidator<UpdateProviderFlagRequest>
{
    public UpdateProviderFlagRequestValidator()
    {
        RuleFor(x => x.IsFlagged).NotNull().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Reason).OptionalText(500);
    }
}
