using System.Globalization;
using BuildingBlocks.Testing.Time;
using Materials.Domain;
using Materials.Domain.Filaments;

namespace Materials.UnitTests.Filaments;

public sealed class FilamentTests
{
    private static readonly FleetOrganizationId _organizationId = FleetOrganizationId.From(Guid.CreateVersion7());
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Creating_a_filament_keeps_its_organization_and_details_trimmed()
    {
        var details = new FilamentDetails(" Galaxy Black ", " Prusament ", " Black ", Material.PLA, 1.75m, 215, 60);

        var filament = Filament.Create(_organizationId, details, _clock).Value;

        Assert.Equal(
            (_organizationId, "Galaxy Black", "Prusament", "Black", Material.PLA, 1.75m, 215, 60, _clock.GetUtcNow()),
            (filament.OrganizationId, filament.Name, filament.Brand, filament.Color, filament.Material, filament.Diameter, filament.Temperature, filament.BedTemperature, filament.CreatedAt));
    }

    [Fact]
    public void The_id_is_a_version_7_guid_stamped_by_the_clock()
    {
        var filament = Filament.Create(_organizationId, Details(), _clock).Value;

        Assert.Equal(7, filament.Id.Value.Version);
        Assert.Equal(_clock.GetUtcNow().ToUnixTimeMilliseconds(), UnixMilliseconds(filament.Id.Value));
    }

    [Fact]
    public void Text_is_stored_in_NFC()
    {
        var filament = Filament.Create(_organizationId, Details() with { Name = "Cafe\u0301", Color = "Bleu fonce\u0301" }, _clock).Value;

        Assert.Equal(("Caf\u00e9", "Bleu fonc\u00e9"), (filament.Name, filament.Color));
    }

    public static TheoryData<FilamentDetails, string> InvalidDetails => new()
    {
        { Details() with { Name = " " }, MaterialsErrors.FilamentNameInvalid.Code },
        { Details() with { Name = new string('a', Filament.NameMaxLength + 1) }, MaterialsErrors.FilamentNameInvalid.Code },
        { Details() with { Brand = "" }, MaterialsErrors.FilamentBrandInvalid.Code },
        { Details() with { Brand = new string('a', Filament.BrandMaxLength + 1) }, MaterialsErrors.FilamentBrandInvalid.Code },
        { Details() with { Color = "\t" }, MaterialsErrors.FilamentColorInvalid.Code },
        { Details() with { Color = new string('a', Filament.ColorMaxLength + 1) }, MaterialsErrors.FilamentColorInvalid.Code },
        { Details() with { Material = (Material)99 }, MaterialsErrors.FilamentMaterialInvalid.Code },
        { Details() with { Diameter = 0m }, MaterialsErrors.FilamentDiameterInvalid.Code },
        { Details() with { Temperature = 0 }, MaterialsErrors.FilamentTemperatureInvalid.Code },
        { Details() with { Temperature = Filament.MaxTemperature + 1 }, MaterialsErrors.FilamentTemperatureInvalid.Code },
        { Details() with { BedTemperature = 0 }, MaterialsErrors.FilamentBedTemperatureInvalid.Code },
        { Details() with { BedTemperature = Filament.MaxBedTemperature + 1 }, MaterialsErrors.FilamentBedTemperatureInvalid.Code },
    };

    [Theory]
    [MemberData(nameof(InvalidDetails))]
    public void An_invalid_field_fails_with_its_error(FilamentDetails details, string code)
    {
        var result = Filament.Create(_organizationId, details, _clock);

        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public void Every_field_at_its_maximum_is_valid()
    {
        var details = new FilamentDetails(
            new string('a', Filament.NameMaxLength),
            new string('b', Filament.BrandMaxLength),
            new string('c', Filament.ColorMaxLength),
            Material.Other,
            Filament.MaxDiameter,
            Filament.MaxTemperature,
            Filament.MaxBedTemperature);

        Assert.True(Filament.Create(_organizationId, details, _clock).IsSuccess);
    }

    [Fact]
    public void Every_field_at_its_minimum_is_valid()
    {
        Assert.True(Filament.Create(_organizationId, Details() with { Name = "a", Brand = "b", Color = "c", Diameter = 0.01m, Temperature = 1, BedTemperature = 1 }, _clock).IsSuccess);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("1.75")]
    [InlineData("2.85")]
    [InlineData("5")]
    public void A_diameter_above_zero_up_to_5_mm_with_up_to_2_decimals_is_valid(string diameter)
    {
        Assert.True(Filament.IsValidDiameter(decimal.Parse(diameter, CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1.75")]
    [InlineData("5.01")]
    [InlineData("1.755")]
    public void A_diameter_of_zero_or_less_over_5_mm_or_with_more_than_2_decimals_is_invalid(string diameter)
    {
        Assert.False(Filament.IsValidDiameter(decimal.Parse(diameter, CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(Filament.MaxTemperature + 1)]
    public void A_temperature_outside_1_to_500_is_invalid(int temperature)
    {
        Assert.False(Filament.IsValidTemperature(temperature));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(Filament.MaxBedTemperature + 1)]
    public void A_bed_temperature_outside_1_to_200_is_invalid(int bedTemperature)
    {
        Assert.False(Filament.IsValidBedTemperature(bedTemperature));
    }

    private static FilamentDetails Details() => new("Galaxy Black", "Prusament", "Black", Material.PLA, 1.75m, 215, 60);

    /// <summary>The 48-bit Unix millisecond timestamp at the start of a version 7 GUID (RFC 9562).</summary>
    private static long UnixMilliseconds(Guid id) => long.Parse(id.ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
