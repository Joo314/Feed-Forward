using FeedForward.BLL.DTOs.Reports;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class DecideReportRequestValidator : AbstractValidator<DecideReportRequest>
{
    public DecideReportRequestValidator()
    {
        RuleFor(x => x.Status).NotNull().WithErrorCode(ErrorCodes.Required)
            .Must(s => s is null or ReportStatus.Confirmed or ReportStatus.Rejected).WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.AdminNote).OptionalText(500);
        RuleFor(x => x.SuspendProvider).Equal(false).When(x => x.Status == ReportStatus.Rejected).WithErrorCode(ErrorCodes.InvalidValue);
    }
}
