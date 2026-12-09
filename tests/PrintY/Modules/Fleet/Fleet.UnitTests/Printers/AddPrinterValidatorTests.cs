using Fleet.Application.Features.Printers.AddPrinter;
using Fleet.Contracts;
using Fleet.Domain;
using Fleet.Domain.Printers;

namespace Fleet.UnitTests.Printers;

public sealed class AddPrinterValidatorTests
{
    private readonly AddPrinterValidator _validator = new();

    [Fact]
    public void A_site_and_complete_details_are_valid()
    {
        Assert.True(_validator.Validate(Command()).IsValid);
    }

    [Fact]
    public void An_empty_site_id_is_invalid()
    {
        var result = _validator.Validate(Command() with { SiteId = default });

        Assert.Equal(nameof(AddPrinterCommand.SiteId), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(nameof(AddPrinterCommand.Name))]
    [InlineData(nameof(AddPrinterCommand.Manufacturer))]
    [InlineData(nameof(AddPrinterCommand.Model))]
    [InlineData(nameof(AddPrinterCommand.SerialNumber))]
    public void A_missing_text_field_is_invalid(string field)
    {
        var result = _validator.Validate(With(field, null!));

        Assert.Equal(field, Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(nameof(AddPrinterCommand.Name), Names.MaxLength + 1)]
    [InlineData(nameof(AddPrinterCommand.Manufacturer), Printer.TextMaxLength + 1)]
    [InlineData(nameof(AddPrinterCommand.Model), Printer.TextMaxLength + 1)]
    [InlineData(nameof(AddPrinterCommand.SerialNumber), Printer.TextMaxLength + 1)]
    public void A_text_field_over_its_maximum_length_is_invalid(string field, int length)
    {
        var result = _validator.Validate(With(field, new string('a', length)));

        Assert.Equal(field, Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("10.5")]
    [InlineData("0.4001")]
    public void An_invalid_nozzle_size_is_invalid(string size)
    {
        var result = _validator.Validate(Command() with { NozzleSize = decimal.Parse(size, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal(nameof(AddPrinterCommand.NozzleSize), Assert.Single(result.Errors).PropertyName);
    }

    private static AddPrinterCommand Command() => new(SiteId.New(), "Bay 1", "Prusa", "MK4S", "CZPX1234", 0.4m);

    private static AddPrinterCommand With(string field, string value) => field switch
    {
        nameof(AddPrinterCommand.Name) => Command() with { Name = value },
        nameof(AddPrinterCommand.Manufacturer) => Command() with { Manufacturer = value },
        nameof(AddPrinterCommand.Model) => Command() with { Model = value },
        _ => Command() with { SerialNumber = value },
    };
}
