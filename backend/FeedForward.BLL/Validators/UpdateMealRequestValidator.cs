using FeedForward.BLL.DTOs.Meals;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class UpdateMealRequestValidator : AbstractValidator<UpdateMealRequest>
{
    public UpdateMealRequestValidator() => Include(new CreateMealRequestValidator());
}
