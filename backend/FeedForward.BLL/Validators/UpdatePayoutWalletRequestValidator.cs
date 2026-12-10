using FeedForward.BLL.DTOs.Payouts;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Helpers;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class UpdatePayoutWalletRequestValidator : AbstractValidator<UpdatePayoutWalletRequest>
{
    public UpdatePayoutWalletRequestValidator()
    {
        RuleFor(x => x.WalletNumber).NotEmpty().WithErrorCode(ErrorCodes.Required)
            .Matches(InputRules.PhonePattern).WithErrorCode(ErrorCodes.PhoneInvalid);
        RuleFor(x => x.Issuer).NotNull().WithErrorCode(ErrorCodes.Required).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
    }
}
