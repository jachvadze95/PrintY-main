using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Domain.Text;
using Materials.Contracts;

namespace Materials.Domain.Filaments;

/// <summary>
/// A filament type an organization prints with (ADR 0007): what it is, not a physical spool. Spools, their stock,
/// usage and cost reference it and come with Y2 (#25).
/// </summary>
public sealed class Filament
{
    public const int NameMaxLength = 200;

    public const int BrandMaxLength = 100;

    public const int ColorMaxLength = 100;

    /// <summary>The largest diameter, in mm; the column is <c>numeric(4,2)</c>.</summary>
    public const decimal MaxDiameter = 5m;

    public const int DiameterDecimals = 2;

    /// <summary>The highest nozzle temperature, in degrees C.</summary>
    public const int MaxTemperature = 500;

    /// <summary>The highest bed temperature, in degrees C.</summary>
    public const int MaxBedTemperature = 200;

    private Filament()
    {
        Name = null!;
        Brand = null!;
        Color = null!;
    }

    private Filament(FilamentId id, FleetOrganizationId organizationId, FilamentDetails details, DateTimeOffset createdAt)
    {
        Id = id;
        OrganizationId = organizationId;
        Name = details.Name;
        Brand = details.Brand;
        Color = details.Color;
        Material = details.Material;
        Diameter = details.Diameter;
        Temperature = details.Temperature;
        BedTemperature = details.BedTemperature;
        CreatedAt = createdAt;
    }

    public FilamentId Id { get; private set; }

    public FleetOrganizationId OrganizationId { get; private set; }

    public string Name { get; private set; }

    public string Brand { get; private set; }

    /// <summary>The colour as entered, free text.</summary>
    public string Color { get; private set; }

    public Material Material { get; private set; }

    /// <summary>The filament diameter, in mm.</summary>
    public decimal Diameter { get; private set; }

    /// <summary>The nozzle temperature, in degrees C.</summary>
    public int Temperature { get; private set; }

    /// <summary>The bed temperature, in degrees C.</summary>
    public int BedTemperature { get; private set; }

    /// <summary>When the filament was added, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>A filament type of <paramref name="organizationId"/>. Text fields are put in NFC and trimmed (<see cref="TextNormalizer"/>).</summary>
    public static Result<Filament> Create(FleetOrganizationId organizationId, FilamentDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(clock);

        var name = TextNormalizer.Normalize(details.Name, NameMaxLength);
        var brand = TextNormalizer.Normalize(details.Brand, BrandMaxLength);
        var color = TextNormalizer.Normalize(details.Color, ColorMaxLength);
        var error = name is null ? MaterialsErrors.FilamentNameInvalid
            : brand is null ? MaterialsErrors.FilamentBrandInvalid
            : color is null ? MaterialsErrors.FilamentColorInvalid
            : !Enum.IsDefined(details.Material) ? MaterialsErrors.FilamentMaterialInvalid
            : !IsValidDiameter(details.Diameter) ? MaterialsErrors.FilamentDiameterInvalid
            : !IsValidTemperature(details.Temperature) ? MaterialsErrors.FilamentTemperatureInvalid
            : !IsValidBedTemperature(details.BedTemperature) ? MaterialsErrors.FilamentBedTemperatureInvalid
            : null;
        if (error is not null)
        {
            return error;
        }

        var normalized = details with { Name = name!, Brand = brand!, Color = color! };
        return new Filament(StronglyTypedId.New<FilamentId>(clock), organizationId, normalized, clock.GetUtcNow());
    }

    /// <summary>Greater than 0, at most <see cref="MaxDiameter"/> mm, with at most <see cref="DiameterDecimals"/> decimals.</summary>
    public static bool IsValidDiameter(decimal diameter) =>
        diameter is > 0 and <= MaxDiameter && decimal.Round(diameter, DiameterDecimals) == diameter;

    /// <summary>From 1 to <see cref="MaxTemperature"/> degrees C.</summary>
    public static bool IsValidTemperature(int temperature) => temperature is > 0 and <= MaxTemperature;

    /// <summary>From 1 to <see cref="MaxBedTemperature"/> degrees C.</summary>
    public static bool IsValidBedTemperature(int bedTemperature) => bedTemperature is > 0 and <= MaxBedTemperature;
}

/// <summary>What describes a filament type, as entered. Diameter in mm, temperatures in degrees C.</summary>
public sealed record FilamentDetails(
    string Name,
    string Brand,
    string Color,
    Material Material,
    decimal Diameter,
    int Temperature,
    int BedTemperature);
