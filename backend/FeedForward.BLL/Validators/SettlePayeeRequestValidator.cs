using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class SettlePayeeRequestValidator : AbstractValidator<SettlePayeeRequest>
{
    public SettlePayeeRequestValidator()
    {
        RuleFor(x => x.PayeeType).NotNull().WithErrorCode(ErrorCodes.Required).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.PayeeId).NotNull().WithErrorCode(ErrorCodes.Required).GreaterThan(0).WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.TransferRef).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .MaximumLength(80).WithErrorCode(ErrorCodes.TooLong)
            .Matches("^[A-Za-z0-9 ._/-]+$").WithErrorCode(ErrorCodes.InvalidValue);
    }
}
