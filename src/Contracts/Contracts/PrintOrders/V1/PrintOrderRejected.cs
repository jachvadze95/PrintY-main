namespace Contracts.PrintOrders.V1;

/// <summary>PrintY Jobs -&gt; PrintX Orders: the order cannot be printed.</summary>
public sealed record PrintOrderRejected : IIntegrationEvent
{
    public const string MessageType = "printorders.rejected.v1";

    public required Guid EventId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required Guid OrderRef { get; init; }

    /// <summary>One of <see cref="PrintOrderRejectionReasons"/>. Readers map unknown values to their own "unknown".</summary>
    public required string ReasonCode { get; init; }

    /// <summary>Safe to show to the customer.</summary>
    public required string Message { get; init; }
}
