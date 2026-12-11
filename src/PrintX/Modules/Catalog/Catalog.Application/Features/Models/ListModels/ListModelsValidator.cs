using FluentValidation;

namespace Catalog.Application.Features.Models.ListModels;

public sealed class ListModelsValidator : AbstractValidator<ListModelsQuery>
{
    public ListModelsValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, ListModelsQuery.MaxPageSize);
    }
}
