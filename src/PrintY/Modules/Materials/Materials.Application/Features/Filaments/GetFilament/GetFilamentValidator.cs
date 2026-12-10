using FluentValidation;

namespace Materials.Application.Features.Filaments.GetFilament;

public sealed class GetFilamentValidator : AbstractValidator<GetFilamentQuery>
{
    public GetFilamentValidator() =>
        RuleFor(q => q.FilamentId.Value).NotEmpty().OverridePropertyName(nameof(GetFilamentQuery.FilamentId));
}
