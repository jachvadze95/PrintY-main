namespace Contracts.PrintOrders.V1;

/// <summary>What was printed for one item of a completed order.</summary>
public sealed record PrintOrderCompletedItem
{
    public required Guid ItemRef { get; init; }

    public required int QuantityPrinted { get; init; }

    public required int QuantityFailed { get; init; }
}
