using FeedForward.BLL.DTOs.Proofs;
using FeedForward.BLL.Errors;
using FeedForward.DAL.Enums;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ReviewProofRequestValidator : AbstractValidator<ReviewProofRequest>
{
    public ReviewProofRequestValidator()
    {
        RuleFor(x => x.Status).NotNull().WithErrorCode(ErrorCodes.Required)
            .Must(s => s is null or ProofStatus.ApprovedByAdmin or ProofStatus.RejectedByAdmin).WithErrorCode(ErrorCodes.InvalidValue);
    }
}
