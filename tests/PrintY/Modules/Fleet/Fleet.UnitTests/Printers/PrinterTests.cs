using BuildingBlocks.Testing.Time;
using Fleet.Contracts;
using Fleet.Domain;
using Fleet.Domain.Printers;

namespace Fleet.UnitTests.Printers;

public sealed class PrinterTests
{
    private static readonly SiteId _siteId = SiteId.New();
    private static readonly OrganizationId _organizationId = OrganizationId.New();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Creating_a_printer_keeps_its_site_organization_and_details_trimmed()
    {
        var result = Printer.Create(_siteId, _organizationId, new(" Bay 1 ", " Prusa ", " MK4S ", " CZPX1234 ", 0.4m), _clock);

        var printer = result.Value;
        Assert.NotEqual(default, printer.Id);
        Assert.Equal(
            (_siteId, _organizationId, "Bay 1", "Prusa", "MK4S", "CZPX1234", 0.4m, _clock.GetUtcNow()),
            (printer.SiteId, printer.OrganizationId, printer.Name, printer.Manufacturer, printer.Model, printer.SerialNumber, printer.NozzleSize, printer.CreatedAt));
    }

    [Fact]
    public void Text_is_stored_in_NFC()
    {
        var printer = Printer.Create(_siteId, _organizationId, new("Café", "Prusa", "MK4S", "SN-é", 0.4m), _clock).Value;

        Assert.Equal(("Café", "SN-é"), (printer.Name, printer.SerialNumber));
    }

    public static TheoryData<PrinterDetails, string> InvalidDetails => new()
    {
        { new(" ", "Prusa", "MK4S", "SN1", 0.4m), FleetErrors.PrinterNameInvalid.Code },
        { new(new string('a', Names.MaxLength + 1), "Prusa", "MK4S", "SN1", 0.4m), FleetErrors.PrinterNameInvalid.Code },
        { new("Bay 1", "", "MK4S", "SN1", 0.4m), FleetErrors.PrinterManufacturerInvalid.Code },
        { new("Bay 1", new string('a', Printer.TextMaxLength + 1), "MK4S", "SN1", 0.4m), FleetErrors.PrinterManufacturerInvalid.Code },
        { new("Bay 1", "Prusa", "  ", "SN1", 0.4m), FleetErrors.PrinterModelInvalid.Code },
        { new("Bay 1", "Prusa", new string('a', Printer.TextMaxLength + 1), "SN1", 0.4m), FleetErrors.PrinterModelInvalid.Code },
        { new("Bay 1", "Prusa", "MK4S", "", 0.4m), FleetErrors.PrinterSerialNumberInvalid.Code },
        { new("Bay 1", "Prusa", "MK4S", new string('a', Printer.TextMaxLength + 1), 0.4m), FleetErrors.PrinterSerialNumberInvalid.Code },
        { new("Bay 1", "Prusa", "MK4S", "SN1", 0m), FleetErrors.PrinterNozzleSizeInvalid.Code },
    };

    [Theory]
    [MemberData(nameof(InvalidDetails))]
    public void A_missing_or_too_long_field_fails_with_its_error(PrinterDetails details, string code)
    {
        var result = Printer.Create(_siteId, _organizationId, details, _clock);

        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public void A_field_at_its_maximum_length_is_valid()
    {
        var text = new string('a', Printer.TextMaxLength);

        var result = Printer.Create(_siteId, _organizationId, new(new string('a', Names.MaxLength), text, text, text, 0.4m), _clock);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("0.001")]
    [InlineData("0.4")]
    [InlineData("10")]
    public void A_nozzle_size_above_zero_up_to_10_mm_with_up_to_3_decimals_is_valid(string size)
    {
        Assert.True(Printer.IsValidNozzleSize(decimal.Parse(size, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.4")]
    [InlineData("10.001")]
    [InlineData("0.0004")]
    public void A_nozzle_size_of_zero_or_less_over_10_mm_or_with_more_than_3_decimals_is_invalid(string size)
    {
        Assert.False(Printer.IsValidNozzleSize(decimal.Parse(size, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Serial_numbers_compare_ignoring_case()
    {
        Assert.Equal(Printer.SerialNumberKey("czpx-1234"), Printer.SerialNumberKey("CZPX-1234"));
    }

    [Fact]
    public void A_Georgian_serial_number_in_Mtavruli_has_the_key_of_it_in_Mkhedruli()
    {
        var mkhedruli = Printer.Create(_siteId, _organizationId, new("Bay 1", "Prusa", "MK4S", "სერია", 0.4m), _clock).Value;
        var mtavruli = Printer.Create(_siteId, _organizationId, new("Bay 2", "Prusa", "MK4S", "ᲡᲔᲠᲘᲐ", 0.4m), _clock).Value;

        Assert.Equal(Printer.SerialNumberKey(mkhedruli.SerialNumber), Printer.SerialNumberKey(mtavruli.SerialNumber));
    }
}
