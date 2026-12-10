using FeedForward.BLL.DTOs.Funds;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListLedgerRequestValidator : AbstractValidator<ListLedgerRequest>
{
    public ListLedgerRequestValidator() => Include(new PageRequestValidator());
}
