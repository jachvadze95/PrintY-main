using Fleet.Contracts;
using Fleet.Domain.Printers;

namespace Fleet.Application.Printers;

/// <summary>
/// Adds <see cref="Printer"/> aggregates for commands. Handlers never save: the transaction middleware saves and
/// commits after a successful Result, and rolls back after a failed one.
/// </summary>
public interface IPrinterRepository
{
    /// <summary>Whether a printer of <paramref name="organizationId"/> has this serial number, ignoring case (<see cref="Printer.SerialNumberKey"/>).</summary>
    Task<bool> SerialNumberTakenAsync(OrganizationId organizationId, string serialNumber, CancellationToken cancellationToken);

    void Add(Printer printer);
}
