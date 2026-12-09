using Fleet.Contracts;

namespace Fleet.Application.Printers;

/// <summary>Read-only projections of printers for queries, untracked.</summary>
public interface IPrinterReader
{
    /// <summary>The printer, or <see langword="null"/>. With Y1 (#24) only printers of organizations the caller may see.</summary>
    Task<PrinterResponse?> GetAsync(PrinterId id, CancellationToken cancellationToken);

    Task<PrinterSummary?> FindSummaryAsync(PrinterId id, CancellationToken cancellationToken);
}
