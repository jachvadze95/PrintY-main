using Fleet.Domain;
using FluentValidation;

namespace Fleet.Application.Features.Organizations.AddSite;

public sealed class AddSiteValidator : AbstractValidator<AddSiteCommand>
{
    public AddSiteValidator()
    {
        RuleFor(c => c.OrganizationId.Value).NotEmpty().OverridePropertyName(nameof(AddSiteCommand.OrganizationId));
        RuleFor(c => c.Name)
            .Must(name => Names.Normalize(name) is not null)
            .WithMessage($"Name is required and at most {Names.MaxLength} characters long after trimming.");
    }
}
