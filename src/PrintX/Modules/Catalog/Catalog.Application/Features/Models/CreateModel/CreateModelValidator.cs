using BuildingBlocks.Domain.Text;
using Catalog.Domain.Models;
using FluentValidation;

namespace Catalog.Application.Features.Models.CreateModel;

public sealed class CreateModelValidator : AbstractValidator<CreateModelCommand>
{
    /// <summary>The rules for clients, in the endpoint's OpenAPI description.</summary>
    public static readonly string Rules =
        $"name is required, at most {Model.NameMaxLength} characters after trimming. description is optional, at most {Model.DescriptionMaxLength} characters after trimming.";

    public CreateModelValidator()
    {
        RuleFor(c => c.Name)
            .Must(name => TextNormalizer.Normalize(name, Model.NameMaxLength) is not null)
            .WithMessage($"Name is required and at most {Model.NameMaxLength} characters long after trimming.");
        RuleFor(c => c.Description)
            .Must(IsValidDescription)
            .WithMessage($"Description is at most {Model.DescriptionMaxLength} characters long after trimming.");
    }

    /// <summary>Missing or blank is fine; otherwise the trimmed text fits.</summary>
    public static bool IsValidDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) || TextNormalizer.Normalize(description, Model.DescriptionMaxLength) is not null;
}
