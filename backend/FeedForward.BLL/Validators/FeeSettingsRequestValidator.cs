using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// CLASSES_SPECS FeeSetting ranges. Gateway values are never above Paymob's real rate (2.75 % + 3 EGP incl. tax).
public class FeeSettingsRequestValidator : AbstractValidator<FeeSettingsRequest>
{
    public FeeSettingsRequestValidator()
    {
        RuleFor(x => x.DeliveryPercent).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 50m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.PlatformPercent).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 20m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.GatewayPercent).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 2.75m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.GatewayFixed).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 3m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.MaxReassignAttempts).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(1, 10).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.PaymentTimeoutMin).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(5, 60).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.AcceptTimeoutMin).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(5, 120).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.PickupTimeoutMin).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(5, 180).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.DeliveryTimeoutMin).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(10, 240).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
