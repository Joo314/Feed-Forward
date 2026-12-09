using FeedForward.BLL.DTOs.Auth;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// FR-01.1, BR-12. Uniqueness of email / phone and the admin code are checked again in AuthService.
public class RegisterUserRequestValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserRequestValidator()
    {
        RuleFor(x => x.Name).ValidText(2, 100);
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password).ValidPassword();
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Role).NotNull().WithErrorCode(ErrorCodes.Required)
            .IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);

        When(x => x.Role == UserRole.Admin, () =>
        {
            RuleFor(x => x.AdminCode).NotEmpty().WithErrorCode(ErrorCodes.Required);
        });

        When(x => x.Role == UserRole.Restaurant, () =>
        {
            RuleFor(x => x.RestaurantName).ValidText(2, 150);
            RuleFor(x => x.Address).ValidText(5, 255);
            RuleFor(x => x.Latitude).ValidLatitude();
            RuleFor(x => x.Longitude).ValidLongitude();
        });

        When(x => x.Role == UserRole.DeliveryProvider, () =>
        {
            RuleFor(x => x.VehicleType).NotNull().WithErrorCode(ErrorCodes.Required)
                .IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
            RuleFor(x => x.LocationConsent).NotNull().WithErrorCode(ErrorCodes.Required);
        });
    }
}
