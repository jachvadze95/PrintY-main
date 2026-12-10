using BuildingBlocks.Domain.Results;
using Materials.Domain.Filaments;

namespace Materials.Domain;

/// <summary>The Materials module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class MaterialsErrors
{
    public static readonly Error FilamentNameInvalid = Error.Validation(
        "Materials.Filament.NameInvalid", $"A filament name is required and at most {Filament.NameMaxLength} characters long.");

    public static readonly Error FilamentBrandInvalid = Error.Validation(
        "Materials.Filament.BrandInvalid", $"A brand is required and at most {Filament.BrandMaxLength} characters long.");

    public static readonly Error FilamentColorInvalid = Error.Validation(
        "Materials.Filament.ColorInvalid", $"A color is required and at most {Filament.ColorMaxLength} characters long.");

    public static readonly Error FilamentMaterialInvalid = Error.Validation(
        "Materials.Filament.MaterialInvalid", $"A material is one of {string.Join(", ", Enum.GetNames<Material>())}.");

    public static readonly Error FilamentDiameterInvalid = Error.Validation(
        "Materials.Filament.DiameterInvalid", $"A diameter is greater than 0 and at most {Filament.MaxDiameter} mm, with at most {Filament.DiameterDecimals} decimals.");

    public static readonly Error FilamentTemperatureInvalid = Error.Validation(
        "Materials.Filament.TemperatureInvalid", $"A temperature is from 1 to {Filament.MaxTemperature} degrees C.");

    public static readonly Error FilamentBedTemperatureInvalid = Error.Validation(
        "Materials.Filament.BedTemperatureInvalid", $"A bed temperature is from 1 to {Filament.MaxBedTemperature} degrees C.");

    public static readonly Error FilamentNotFound = Error.NotFound(
        "Materials.Filament.NotFound", "The filament does not exist.");

    public static readonly Error OrganizationNotFound = Error.NotFound(
        "Materials.Organization.NotFound", "The organization does not exist.");
}
