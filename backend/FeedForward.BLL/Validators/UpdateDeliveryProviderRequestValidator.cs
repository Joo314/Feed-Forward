using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// FR-04.2, BR-12: VehicleType in {OnFoot, Bicycle, Motorcycle, Car}.
public class UpdateDeliveryProviderRequestValidator : AbstractValidator<UpdateDeliveryProviderRequest>
{
    public UpdateDeliveryProviderRequestValidator()
    {
        RuleFor(x => x.VehicleType).NotNull().WithErrorCode(ErrorCodes.Required)
            .IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.LocationConsent).NotNull().WithErrorCode(ErrorCodes.Required);
    }
}
