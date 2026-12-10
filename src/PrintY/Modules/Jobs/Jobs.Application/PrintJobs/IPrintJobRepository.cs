using Jobs.Contracts;
using Jobs.Domain.PrintJobs;

namespace Jobs.Application.PrintJobs;

/// <summary>
/// Adds and loads <see cref="PrintJob"/> aggregates for commands. Handlers never save: the transaction middleware saves
/// and commits after a successful Result, and rolls back after a failed one.
/// </summary>
public interface IPrintJobRepository
{
    void Add(PrintJob printJob);

    Task<PrintJob?> GetAsync(PrintJobId id, CancellationToken cancellationToken);
}
