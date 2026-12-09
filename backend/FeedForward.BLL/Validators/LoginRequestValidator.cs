using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Login).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MaximumLength(150).WithErrorCode(ErrorCodes.TooLong);
        RuleFor(x => x.Password).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MaximumLength(100).WithErrorCode(ErrorCodes.TooLong);
    }
}
