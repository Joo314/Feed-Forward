using FeedForward.BLL.DTOs.Reports;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class CreateReportRequestValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportRequestValidator()
    {
        RuleFor(x => x.Reason).ValidText(10, 500);
    }
}
