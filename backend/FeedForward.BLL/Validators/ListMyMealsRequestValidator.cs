using FeedForward.BLL.DTOs.Meals;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListMyMealsRequestValidator : AbstractValidator<ListMyMealsRequest>
{
    public ListMyMealsRequestValidator()
    {
        Include(new PageRequestValidator());
        RuleFor(x => x.Status).IsInEnum().WithErrorCode(ErrorCodes.InvalidValue);
    }
}
