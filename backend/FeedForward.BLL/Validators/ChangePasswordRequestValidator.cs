using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.NewPassword).ValidPassword();
    }
}
