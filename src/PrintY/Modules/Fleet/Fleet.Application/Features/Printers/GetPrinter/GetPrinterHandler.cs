using BuildingBlocks.Domain.Results;
using Fleet.Application.Printers;
using Fleet.Domain;

namespace Fleet.Application.Features.Printers.GetPrinter;

public static class GetPrinterHandler
{
    public static async Task<Result<PrinterResponse>> HandleAsync(GetPrinterQuery query, IPrinterReader printers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(printers);

        return await printers.GetAsync(query.PrinterId, cancellationToken) is { } printer
            ? printer
            : FleetErrors.PrinterNotFound;
    }
}
