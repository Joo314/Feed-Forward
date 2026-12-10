using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class UploadProofRequestValidator : AbstractValidator<UploadProofRequest>
{
    public UploadProofRequestValidator()
    {
        RuleFor(x => x.CaptureToken).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MaximumLength(100).WithErrorCode(ErrorCodes.TooLong);
    }
}
