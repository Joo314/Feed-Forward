using FeedForward.BLL.DTOs.Admin;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class AreaRequestValidator : AbstractValidator<AreaRequest>
{
    public AreaRequestValidator()
    {
        RuleFor(x => x.NameAr).ValidText(2, 100);
        RuleFor(x => x.NameEn).ValidText(2, 100);
        RuleFor(x => x.Latitude).ValidLatitude();
        RuleFor(x => x.Longitude).ValidLongitude();
    }
}
