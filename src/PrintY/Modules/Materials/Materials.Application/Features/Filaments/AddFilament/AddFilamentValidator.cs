using BuildingBlocks.Domain.Text;
using FluentValidation;
using Materials.Domain.Filaments;

namespace Materials.Application.Features.Filaments.AddFilament;

public sealed class AddFilamentValidator : AbstractValidator<AddFilamentCommand>
{
    /// <summary>The rules for clients, in the endpoint's OpenAPI description; built from the values the validator checks.</summary>
    public static readonly string Rules =
        $"material is one of {string.Join(", ", Enum.GetNames<Material>())}, spelled exactly. diameter is in mm (greater than 0, at most "
        + $"{Filament.MaxDiameter}, at most {Filament.DiameterDecimals} decimals); temperature (1 to {Filament.MaxTemperature}) and "
        + $"bedTemperature (1 to {Filament.MaxBedTemperature}) are in degrees C.";

    public AddFilamentValidator()
    {
        RuleFor(c => c.OrganizationId.Value).NotEmpty().OverridePropertyName(nameof(AddFilamentCommand.OrganizationId));
        RuleFor(c => c.Name).Must(text => IsValidText(text, Filament.NameMaxLength)).WithMessage(TextMessage(nameof(AddFilamentCommand.Name), Filament.NameMaxLength));
        RuleFor(c => c.Brand).Must(text => IsValidText(text, Filament.BrandMaxLength)).WithMessage(TextMessage(nameof(AddFilamentCommand.Brand), Filament.BrandMaxLength));
        RuleFor(c => c.Color).Must(text => IsValidText(text, Filament.ColorMaxLength)).WithMessage(TextMessage(nameof(AddFilamentCommand.Color), Filament.ColorMaxLength));
        RuleFor(c => c.Material)
            .Must(IsMaterialName)
            .WithMessage($"Material is one of {string.Join(", ", Enum.GetNames<Material>())}, spelled exactly.");
        RuleFor(c => c.Diameter)
            .Must(Filament.IsValidDiameter)
            .WithMessage($"Diameter is greater than 0 and at most {Filament.MaxDiameter} mm, with at most {Filament.DiameterDecimals} decimals.");
        RuleFor(c => c.Temperature)
            .Must(Filament.IsValidTemperature)
            .WithMessage($"Temperature is from 1 to {Filament.MaxTemperature} degrees C.");
        RuleFor(c => c.BedTemperature)
            .Must(Filament.IsValidBedTemperature)
            .WithMessage($"BedTemperature is from 1 to {Filament.MaxBedTemperature} degrees C.");
    }

    /// <summary>An exact, case-sensitive name. Not <c>Enum.TryParse</c>, which also accepts numbers and other casings.</summary>
    public static bool IsMaterialName(string? material) =>
        material is not null && Enum.IsDefined(typeof(Material), material);

    /// <summary>The <see cref="Material"/> named exactly by <paramref name="text"/>; false for anything <see cref="IsMaterialName"/> rejects, numbers included.</summary>
    public static bool TryParseMaterial(string? text, out Material material)
    {
        material = default;
        return IsMaterialName(text) && Enum.TryParse(text, ignoreCase: false, out material);
    }

    private static bool IsValidText(string text, int maxLength) => TextNormalizer.Normalize(text, maxLength) is not null;

    private static string TextMessage(string field, int maxLength) => $"{field} is required and at most {maxLength} characters long after trimming.";
}
