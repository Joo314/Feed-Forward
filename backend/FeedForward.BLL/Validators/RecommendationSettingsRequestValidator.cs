using FeedForward.BLL.DTOs.Admin;
using FeedForward.BLL.Errors;
using FluentValidation;

namespace FeedForward.BLL.Validators;

// CLASSES_SPECS RecommendationSetting ranges; the three AHP weights sum to 1.
public class RecommendationSettingsRequestValidator : AbstractValidator<RecommendationSettingsRequest>
{
    public RecommendationSettingsRequestValidator()
    {
        RuleFor(x => x.SwingCost).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 1m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.SwingArea).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 1m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.SwingUrgency).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 1m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x).Must(x => x.SwingCost + x.SwingArea + x.SwingUrgency == 1m)
            .When(x => x.SwingCost.HasValue && x.SwingArea.HasValue && x.SwingUrgency.HasValue)
            .WithName("swingCost").OverridePropertyName("swingCost").WithErrorCode(ErrorCodes.WeightsMustSumToOne);
        RuleFor(x => x.SavingsRange).NotNull().WithErrorCode(ErrorCodes.Required).ExclusiveBetween(0m, 1m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.AreaRadiusKm).NotNull().WithErrorCode(ErrorCodes.Required).ExclusiveBetween(0m, 100m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.MinLeadMinutes).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(15, 240).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.MinOverlapMinutes).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(5, 120).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.UrgencyHorizonMinutes).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(30, 1440).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.TieEpsilon).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(0m, 0.2m).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.TopK).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(1, 50).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.MaxRestaurantsPerDonation).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(1, 10).WithErrorCode(ErrorCodes.OutOfRange);
        RuleFor(x => x.OptimizerTimeLimitMs).NotNull().WithErrorCode(ErrorCodes.Required).InclusiveBetween(100, 2500).WithErrorCode(ErrorCodes.OutOfRange);
    }
}
