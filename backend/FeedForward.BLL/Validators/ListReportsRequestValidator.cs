using FeedForward.BLL.DTOs.Reports;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListReportsRequestValidator : AbstractValidator<ListReportsRequest>
{
    public ListReportsRequestValidator() => Include(new PageRequestValidator());
}
