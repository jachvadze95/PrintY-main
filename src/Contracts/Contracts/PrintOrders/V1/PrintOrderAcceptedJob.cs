namespace Contracts.PrintOrders.V1;

/// <summary>A PrintY job created for one item of an accepted order.</summary>
public sealed record PrintOrderAcceptedJob
{
    /// <summary>PrintY's reference for the job.</summary>
    public required Guid JobRef { get; init; }

    public required Guid ItemRef { get; init; }
}
