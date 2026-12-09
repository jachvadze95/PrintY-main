using BuildingBlocks.Domain.Results;
using Fleet.Application.Printers;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.Application.Features.Printers.FindPrinter;

/// <summary>Answers <see cref="Contracts.FindPrinter"/> for other PrintY modules. No role check: the caller authorized its own request.</summary>
public static class FindPrinterHandler
{
    public static async Task<Result<PrinterSummary>> HandleAsync(Contracts.FindPrinter query, IPrinterReader printers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(printers);

        return await printers.FindSummaryAsync(query.PrinterId, cancellationToken) is { } printer
            ? printer
            : FleetErrors.PrinterNotFound;
    }
}
