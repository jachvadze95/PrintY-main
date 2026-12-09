namespace Contracts.PrintOrders.V1;

/// <summary>
/// PrintX Orders -&gt; PrintY Jobs: PrintX asks PrintY to cancel an order. Part of V1 so the wire shape is fixed
/// now; the PrintY handler comes in a later issue.
/// </summary>
public sealed record PrintOrderCancelRequested : IIntegrationEvent
{
    public const string MessageType = "printorders.cancel-requested.v1";

    public required Guid EventId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required Guid OrderRef { get; init; }

    public required string Reason { get; init; }
}
