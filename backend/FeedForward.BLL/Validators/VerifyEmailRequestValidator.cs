using FeedForward.BLL.DTOs.Auth;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Code).ValidOtp();
    }
}
