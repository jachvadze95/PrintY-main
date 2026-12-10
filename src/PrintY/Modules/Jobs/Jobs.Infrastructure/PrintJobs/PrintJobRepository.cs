using Jobs.Application.PrintJobs;
using Jobs.Contracts;
using Jobs.Domain.PrintJobs;
using Microsoft.EntityFrameworkCore;

namespace Jobs.Infrastructure.PrintJobs;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class PrintJobRepository(JobsDbContext db) : IPrintJobRepository
{
    public void Add(PrintJob printJob) => db.PrintJobs.Add(printJob);

    public Task<PrintJob?> GetAsync(PrintJobId id, CancellationToken cancellationToken) =>
        db.PrintJobs.SingleOrDefaultAsync(j => j.Id == id, cancellationToken);
}
