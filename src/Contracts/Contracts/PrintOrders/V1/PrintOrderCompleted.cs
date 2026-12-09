namespace Contracts.PrintOrders.V1;

/// <summary>
/// PrintY Jobs -&gt; PrintX Orders: every job of the order has finished. Terminal: readers ignore any
/// <see cref="PrintJobStatusChanged"/> for the order that arrives after it.
/// </summary>
public sealed record PrintOrderCompleted : IIntegrationEvent
{
    public const string MessageType = "printorders.completed.v1";

    public required Guid EventId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required Guid OrderRef { get; init; }

    public required DateTimeOffset CompletedAt { get; init; }

    /// <summary>One of <see cref="PrintOrderOutcomes"/>. Readers map unknown values to their own "unknown".</summary>
    public required string Outcome { get; init; }

    /// <summary>Per-item counts; PrintX refunds failed parts from them.</summary>
    public required IReadOnlyList<PrintOrderCompletedItem> Items { get; init; }
}
