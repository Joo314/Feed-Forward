using FeedForward.BLL.DTOs.Auth;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ResendOtpRequestValidator : AbstractValidator<ResendOtpRequest>
{
    public ResendOtpRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
    }
}
