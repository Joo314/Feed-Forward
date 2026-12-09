using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class UpdateAccountStatusRequestValidator : AbstractValidator<UpdateAccountStatusRequest>
{
    public UpdateAccountStatusRequestValidator()
    {
        // Pending is the starting state only; an administrator cannot set it.
        RuleFor(x => x.Status).NotNull().WithErrorCode(ErrorCodes.Required)
            .Must(s => s is ApprovalStatus.Approved or ApprovalStatus.Rejected or ApprovalStatus.Suspended)
            .WithErrorCode(ErrorCodes.InvalidValue);
        RuleFor(x => x.ReviewNote).OptionalText(500);
    }
}
