using Fleet.Domain;
using FluentValidation;

namespace Fleet.Application.Features.Organizations.CreateOrganization;

public sealed class CreateOrganizationValidator : AbstractValidator<CreateOrganizationCommand>
{
    public CreateOrganizationValidator() =>
        RuleFor(c => c.Name)
            .Must(name => Names.Normalize(name) is not null)
            .WithMessage($"Name is required and at most {Names.MaxLength} characters long after trimming.");
}
