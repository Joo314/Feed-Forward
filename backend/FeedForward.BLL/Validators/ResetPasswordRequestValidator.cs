using FeedForward.BLL.DTOs.Auth;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Code).ValidOtp();
        RuleFor(x => x.NewPassword).ValidPassword();
    }
}
