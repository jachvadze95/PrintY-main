namespace Contracts.PrintOrders.V1;

/// <summary>One line of a <see cref="PrintOrderSubmitted"/> order.</summary>
public sealed record PrintOrderItem
{
    /// <summary>PrintX's reference for the item.</summary>
    public required Guid ItemRef { get; init; }

    public required ModelFileRef ModelFile { get; init; }

    public required string MaterialCode { get; init; }

    public required string ColorCode { get; init; }

    public required int Quantity { get; init; }
}
