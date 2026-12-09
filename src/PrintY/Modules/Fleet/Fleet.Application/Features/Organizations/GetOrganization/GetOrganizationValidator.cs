using FluentValidation;

namespace Fleet.Application.Features.Organizations.GetOrganization;

public sealed class GetOrganizationValidator : AbstractValidator<GetOrganizationQuery>
{
    public GetOrganizationValidator() =>
        RuleFor(q => q.OrganizationId.Value).NotEmpty().OverridePropertyName(nameof(GetOrganizationQuery.OrganizationId));
}
