using Fleet.Application.Printers;
using Fleet.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Fleet.Infrastructure.Printers;

public sealed class PrinterReader(FleetDbContext db) : IPrinterReader
{
    public Task<PrinterResponse?> GetAsync(PrinterId id, CancellationToken cancellationToken) =>
        db.Printers.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PrinterResponse(p.Id, p.SiteId, p.OrganizationId, p.Name, p.Manufacturer, p.Model, p.SerialNumber, p.NozzleSize, p.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PrinterSummary?> FindSummaryAsync(PrinterId id, CancellationToken cancellationToken) =>
        db.Printers.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PrinterSummary(p.Id, p.SiteId, p.OrganizationId))
            .SingleOrDefaultAsync(cancellationToken);
}
