using FeedForward.BLL.DTOs.Profiles;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// FR-04.1, BR-12.
public class UpdateRestaurantRequestValidator : AbstractValidator<UpdateRestaurantRequest>
{
    public UpdateRestaurantRequestValidator()
    {
        RuleFor(x => x.Name).ValidText(2, 150);
        RuleFor(x => x.Address).ValidText(5, 255);
        RuleFor(x => x.Latitude).ValidLatitude();
        RuleFor(x => x.Longitude).ValidLongitude();
    }
}
