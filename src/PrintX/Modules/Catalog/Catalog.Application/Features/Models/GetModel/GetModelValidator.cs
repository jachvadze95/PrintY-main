using FluentValidation;

namespace Catalog.Application.Features.Models.GetModel;

public sealed class GetModelValidator : AbstractValidator<GetModelQuery>
{
    public GetModelValidator() =>
        RuleFor(q => q.ModelId.Value).NotEmpty().OverridePropertyName(nameof(GetModelQuery.ModelId));
}
