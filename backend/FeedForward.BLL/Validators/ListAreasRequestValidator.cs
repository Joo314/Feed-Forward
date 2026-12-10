using FeedForward.BLL.DTOs.Admin;
using FluentValidation;

namespace FeedForward.BLL.Validators;

public class ListAreasRequestValidator : AbstractValidator<ListAreasRequest>
{
    public ListAreasRequestValidator() => Include(new PageRequestValidator());
}
