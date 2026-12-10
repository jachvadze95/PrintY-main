using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Domain.Text;
using Jobs.Contracts;

namespace Jobs.Domain.PrintJobs;

/// <summary>
/// A request to print one model for an organization (ADR 0007). The printer is optional: a job created at order intake
/// has none until scheduling assigns it (ADR 0016). Status transitions come with Y3 (#26); a new job is
/// <see cref="PrintJobStatus.Queued"/>.
/// </summary>
public sealed class PrintJob
{
    /// <summary>
    /// The longest model key; the column size. Equals <c>FileStorageKey.MaxLength</c>: the Application layer checks the
    /// key's format, because Domain may not use BuildingBlocks.Application.
    /// </summary>
    public const int ModelKeyMaxLength = 512;

    public const int CommentMaxLength = 1000;

    private PrintJob()
    {
        ModelKey = null!;
    }

    private PrintJob(PrintJobId id, FleetOrganizationId organizationId, FleetPrinterId? printerId, string modelKey, string? comment, DateTimeOffset createdAt)
    {
        Id = id;
        OrganizationId = organizationId;
        PrinterId = printerId;
        ModelKey = modelKey;
        Comment = comment;
        Status = PrintJobStatus.Queued;
        CreatedAt = createdAt;
    }

    public PrintJobId Id { get; private set; }

    public FleetOrganizationId OrganizationId { get; private set; }

    /// <summary>The printer the job is assigned to; <see langword="null"/> until one is.</summary>
    public FleetPrinterId? PrinterId { get; private set; }

    /// <summary>The storage key of the model file (ADR 0014).</summary>
    public string ModelKey { get; private set; }

    public string? Comment { get; private set; }

    public PrintJobStatus Status { get; private set; }

    /// <summary>When the job was created, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// A queued job. The comment is put in NFC and trimmed (<see cref="TextNormalizer"/>); blank becomes <see langword="null"/>.
    /// </summary>
    public static Result<PrintJob> Create(FleetOrganizationId organizationId, FleetPrinterId? printerId, string modelKey, string? comment, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (string.IsNullOrWhiteSpace(modelKey) || modelKey.Length > ModelKeyMaxLength)
        {
            return JobsErrors.PrintJobModelKeyInvalid;
        }

        string? normalizedComment = null;
        if (!string.IsNullOrWhiteSpace(comment))
        {
            normalizedComment = TextNormalizer.Normalize(comment, CommentMaxLength);
            if (normalizedComment is null)
            {
                return JobsErrors.PrintJobCommentInvalid;
            }
        }

        return new PrintJob(StronglyTypedId.New<PrintJobId>(clock), organizationId, printerId, modelKey, normalizedComment, clock.GetUtcNow());
    }
}
