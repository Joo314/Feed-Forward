using FeedForward.BLL.DTOs.Devices;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class RegisterDeviceRequestValidator : AbstractValidator<RegisterDeviceRequest>
{
    public RegisterDeviceRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MaximumLength(500).WithErrorCode(ErrorCodes.TooLong)
            .Matches(@"^[A-Za-z0-9_:-]+$").WithErrorCode(ErrorCodes.InvalidValue);
    }
}
