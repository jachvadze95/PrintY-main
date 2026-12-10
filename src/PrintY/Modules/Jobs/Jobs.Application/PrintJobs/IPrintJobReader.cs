using Jobs.Contracts;

namespace Jobs.Application.PrintJobs;

/// <summary>Read-only projections of print jobs for queries, untracked.</summary>
public interface IPrintJobReader
{
    /// <summary>The print job, or <see langword="null"/>. With Y1 (#24) only jobs of organizations the caller may see.</summary>
    Task<PrintJobResponse?> GetAsync(PrintJobId id, CancellationToken cancellationToken);
}
