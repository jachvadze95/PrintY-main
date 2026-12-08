namespace Contracts.PrintOrders.V1;

/// <summary>PrintY Jobs -&gt; PrintX Orders: a job of an accepted order changed state.</summary>
public sealed record PrintJobStatusChanged : IIntegrationEvent
{
    public const string MessageType = "printorders.job-status-changed.v1";

    public required Guid EventId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required Guid OrderRef { get; init; }

    public required Guid JobRef { get; init; }

    public required Guid ItemRef { get; init; }

    /// <summary>One of <see cref="PrintJobStatuses"/>. Readers map unknown values to their own "unknown".</summary>
    public required string Status { get; init; }

    /// <summary>0-100 when known.</summary>
    public int? ProgressPercent { get; init; }

    /// <summary>Display name only; printer identity does not cross the boundary.</summary>
    public string? PrinterDisplayName { get; init; }

    /// <summary>
    /// Per-job counter that only goes up. Readers apply an update only if it is greater than the last one
    /// stored for <see cref="JobRef"/>.
    /// </summary>
    public required long Sequence { get; init; }
}
