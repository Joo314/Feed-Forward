using FeedForward.BLL.DTOs.Funds;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// Amount 1-100,000 EGP with at most 2 decimals; "too small to leave meal credit" is checked by the service (needs the fees).
public class CreateRestaurantDonationRequestValidator : AbstractValidator<CreateRestaurantDonationRequest>
{
    public CreateRestaurantDonationRequestValidator()
    {
        RuleFor(x => x.Amount).NotNull().WithErrorCode(ErrorCodes.Required)
            .InclusiveBetween(1m, 100000m).WithErrorCode(ErrorCodes.OutOfRange)
            .Must(a => a is null || decimal.Round(a.Value, 2) == a.Value).WithErrorCode(ErrorCodes.InvalidValue);
    }
}
