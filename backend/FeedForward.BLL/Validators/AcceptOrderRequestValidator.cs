using FeedForward.BLL.DTOs.Deliveries;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// Location is optional, but latitude and longitude come together.
public class AcceptOrderRequestValidator : AbstractValidator<AcceptOrderRequest>
{
    public AcceptOrderRequestValidator()
    {
        RuleFor(x => x.Latitude).ValidLatitude().When(x => x.Latitude.HasValue || x.Longitude.HasValue);
        RuleFor(x => x.Longitude).ValidLongitude().When(x => x.Latitude.HasValue || x.Longitude.HasValue);
    }
}
