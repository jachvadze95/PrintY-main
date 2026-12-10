using Fleet.Application.Features.Printers.GetPrinter;
using Fleet.Contracts;

namespace Fleet.UnitTests.Printers;

public sealed class GetPrinterValidatorTests
{
    private readonly GetPrinterValidator _validator = new();

    [Fact]
    public void A_printer_id_is_valid()
    {
        Assert.True(_validator.Validate(new GetPrinterQuery(PrinterId.New())).IsValid);
    }

    [Fact]
    public void An_empty_printer_id_is_invalid()
    {
        var result = _validator.Validate(new GetPrinterQuery(default));

        Assert.Equal(nameof(GetPrinterQuery.PrinterId), Assert.Single(result.Errors).PropertyName);
    }
}
