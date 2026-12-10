using System.Globalization;
using Fleet.Contracts;
using Materials.Application.Features.Filaments.AddFilament;
using Materials.Domain.Filaments;

namespace Materials.UnitTests.Filaments;

public sealed class AddFilamentValidatorTests
{
    private readonly AddFilamentValidator _validator = new();

    [Fact]
    public void An_organization_and_complete_details_are_valid()
    {
        Assert.True(_validator.Validate(Command()).IsValid);
    }

    [Fact]
    public void An_empty_organization_id_is_invalid()
    {
        var result = _validator.Validate(Command() with { OrganizationId = default });

        Assert.Equal(nameof(AddFilamentCommand.OrganizationId), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(nameof(AddFilamentCommand.Name))]
    [InlineData(nameof(AddFilamentCommand.Brand))]
    [InlineData(nameof(AddFilamentCommand.Color))]
    [InlineData(nameof(AddFilamentCommand.Material))]
    public void A_missing_text_field_is_invalid(string field)
    {
        var result = _validator.Validate(With(field, null!));

        Assert.Equal(field, Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(nameof(AddFilamentCommand.Name), Filament.NameMaxLength + 1)]
    [InlineData(nameof(AddFilamentCommand.Brand), Filament.BrandMaxLength + 1)]
    [InlineData(nameof(AddFilamentCommand.Color), Filament.ColorMaxLength + 1)]
    public void A_text_field_over_its_maximum_length_is_invalid(string field, int length)
    {
        var result = _validator.Validate(With(field, new string('a', length)));

        Assert.Equal(field, Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData("PLA")]
    [InlineData("Nylon")]
    [InlineData("Other")]
    public void A_material_name_spelled_exactly_is_valid(string material)
    {
        Assert.True(_validator.Validate(Command() with { Material = material }).IsValid);
    }

    [Theory]
    [InlineData("pla")]
    [InlineData("1")]
    [InlineData("Wood ")]
    [InlineData("Resin")]
    [InlineData("")]
    public void A_material_that_is_not_an_exact_name_is_invalid(string material)
    {
        var result = _validator.Validate(Command() with { Material = material });

        Assert.Equal(nameof(AddFilamentCommand.Material), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("5.5")]
    [InlineData("1.755")]
    public void An_invalid_diameter_is_invalid(string diameter)
    {
        var result = _validator.Validate(Command() with { Diameter = decimal.Parse(diameter, CultureInfo.InvariantCulture) });

        Assert.Equal(nameof(AddFilamentCommand.Diameter), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Filament.MaxTemperature + 1)]
    public void An_invalid_temperature_is_invalid(int temperature)
    {
        var result = _validator.Validate(Command() with { Temperature = temperature });

        Assert.Equal(nameof(AddFilamentCommand.Temperature), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Filament.MaxBedTemperature + 1)]
    public void An_invalid_bed_temperature_is_invalid(int bedTemperature)
    {
        var result = _validator.Validate(Command() with { BedTemperature = bedTemperature });

        Assert.Equal(nameof(AddFilamentCommand.BedTemperature), Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void The_rules_for_clients_name_every_material_and_the_limits()
    {
        Assert.Equal(
            "material is one of PLA, ABS, PETG, TPU, Nylon, Wood, Carbon, Metal, Other, spelled exactly. diameter is in mm (greater than 0, "
            + "at most 5, at most 2 decimals); temperature (1 to 500) and bedTemperature (1 to 200) are in degrees C.",
            AddFilamentValidator.Rules);
    }

    private static AddFilamentCommand Command() => new(OrganizationId.New(), "Galaxy Black", "Prusament", "Black", "PLA", 1.75m, 215, 60);

    private static AddFilamentCommand With(string field, string value) => field switch
    {
        nameof(AddFilamentCommand.Name) => Command() with { Name = value },
        nameof(AddFilamentCommand.Brand) => Command() with { Brand = value },
        nameof(AddFilamentCommand.Color) => Command() with { Color = value },
        _ => Command() with { Material = value },
    };
}
