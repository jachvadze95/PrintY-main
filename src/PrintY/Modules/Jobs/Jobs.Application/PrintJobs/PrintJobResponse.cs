using Fleet.Contracts;
using Jobs.Contracts;
using Jobs.Domain.PrintJobs;

namespace Jobs.Application.PrintJobs;

/// <summary>A print job; <see cref="Status"/> is a <see cref="PrintJobStatus"/> name and <see cref="PrinterId"/> is null until a printer is assigned.</summary>
public sealed record PrintJobResponse(
    PrintJobId Id,
    OrganizationId OrganizationId,
    PrinterId? PrinterId,
    string ModelKey,
    string? Comment,
    string Status,
    DateTimeOffset CreatedAt)
{
    public static PrintJobResponse From(PrintJob printJob)
    {
        ArgumentNullException.ThrowIfNull(printJob);
        return new(
            printJob.Id,
            printJob.OrganizationId.ToContract(),
            printJob.PrinterId?.ToContract(),
            printJob.ModelKey,
            printJob.Comment,
            printJob.Status.ToString(),
            printJob.CreatedAt);
    }
}
