using Fleet.Application.Printers;
using Fleet.Contracts;
using Fleet.Domain.Printers;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure.Printers;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class PrinterRepository(FleetDbContext db) : IPrinterRepository
{
    public Task<bool> SerialNumberTakenAsync(OrganizationId organizationId, string serialNumber, CancellationToken cancellationToken)
    {
        var key = Printer.SerialNumberKey(serialNumber);
        return db.Printers.AnyAsync(
            p => p.OrganizationId == organizationId && EF.Property<string>(p, PrinterConfiguration.NormalizedSerialNumber) == key,
            cancellationToken);
    }

    public void Add(Printer printer) => db.Printers.Add(printer);
}
