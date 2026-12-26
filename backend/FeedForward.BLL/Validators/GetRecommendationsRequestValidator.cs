using FeedForward.BLL.DTOs.Recommendations;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class GetRecommendationsRequestValidator : AbstractValidator<GetRecommendationsRequest>
{
    public GetRecommendationsRequestValidator()
    {
        RuleFor(x => x.Budget).NotNull().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.Budget).InclusiveBetween(1, 100000).When(x => x.Budget.HasValue).WithErrorCode(ErrorCodes.OutOfRange)
            .PrecisionScale(10, 2, true).When(x => x.Budget.HasValue).WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.MealsCount).NotNull().WithErrorCode(ErrorCodes.Required);
        RuleFor(x => x.MealsCount).InclusiveBetween(1, 100).When(x => x.MealsCount.HasValue).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.AreaId).GreaterThan(0).When(x => x.AreaId.HasValue).WithErrorCode(ErrorCodes.InvalidValue);
    }
}
