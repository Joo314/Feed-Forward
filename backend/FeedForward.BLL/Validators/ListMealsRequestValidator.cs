using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListMealsRequestValidator : AbstractValidator<ListMealsRequest>
{
    public ListMealsRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.Search).OptionalText(100);
        RuleFor(x => x.RestaurantId).GreaterThan(0).When(x => x.RestaurantId.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
