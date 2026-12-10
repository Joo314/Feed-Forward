using FeedForward.BLL.DTOs.Profiles;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListRestaurantsRequestValidator : AbstractValidator<ListRestaurantsRequest>
{
    public ListRestaurantsRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.Search).OptionalText(100);
    }
}
