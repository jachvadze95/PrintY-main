using Fleet.Contracts;
using Materials.Contracts;
using Materials.Domain.Filaments;

namespace Materials.Application.Filaments;

/// <summary>A filament type; <see cref="Material"/> is a <see cref="Domain.Filaments.Material"/> name, <see cref="Diameter"/> is in mm and the temperatures in degrees C.</summary>
public sealed record FilamentResponse(
    FilamentId Id,
    OrganizationId OrganizationId,
    string Name,
    string Brand,
    string Color,
    string Material,
    decimal Diameter,
    int Temperature,
    int BedTemperature,
    DateTimeOffset CreatedAt)
{
    public static FilamentResponse From(Filament filament)
    {
        ArgumentNullException.ThrowIfNull(filament);
        return new(
            filament.Id,
            filament.OrganizationId.ToContract(),
            filament.Name,
            filament.Brand,
            filament.Color,
            filament.Material.ToString(),
            filament.Diameter,
            filament.Temperature,
            filament.BedTemperature,
            filament.CreatedAt);
    }
}
