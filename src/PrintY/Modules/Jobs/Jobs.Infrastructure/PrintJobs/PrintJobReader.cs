using Fleet.Contracts;
using Jobs.Application.PrintJobs;
using Jobs.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Jobs.Infrastructure.PrintJobs;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class PrintJobReader(JobsDbContext db) : IPrintJobReader
{
    public async Task<PrintJobResponse?> GetAsync(PrintJobId id, CancellationToken cancellationToken)
    {
        // Only the needed columns are read, untracked; the Fleet contract IDs are built after the query, as they cannot be translated to SQL.
        var row = await db.PrintJobs.AsNoTracking()
            .Where(j => j.Id == id)
            .Select(j => new
            {
                j.Id,
                OrganizationId = j.OrganizationId.Value,
                PrinterId = j.PrinterId == null ? (Guid?)null : j.PrinterId.Value.Value,
                j.ModelKey,
                j.Comment,
                j.Status,
                j.CreatedAt,
            })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new PrintJobResponse(
                row.Id,
                OrganizationId.From(row.OrganizationId),
                row.PrinterId is { } printerId ? PrinterId.From(printerId) : null,
                row.ModelKey,
                row.Comment,
                row.Status.ToString(),
                row.CreatedAt);
    }
}
