namespace Contracts.PrintOrders.V1;

/// <summary>PrintY Jobs -&gt; PrintX Orders: the order passed validation and has jobs.</summary>
public sealed record PrintOrderAccepted : IIntegrationEvent
{
    public const string MessageType = "printorders.accepted.v1";

    public required Guid EventId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required Guid OrderRef { get; init; }

    public DateTimeOffset? EstimatedCompletion { get; init; }

    public required IReadOnlyList<PrintOrderAcceptedJob> Jobs { get; init; }
}
