using FeedForward.BLL.DTOs.Auth;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class VerifyPhoneRequestValidator : AbstractValidator<VerifyPhoneRequest>
{
    public VerifyPhoneRequestValidator()
    {
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Code).ValidOtp();
    }
}
