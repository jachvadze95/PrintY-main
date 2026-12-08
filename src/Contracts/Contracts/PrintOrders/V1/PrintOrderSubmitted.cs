namespace Contracts.PrintOrders.V1;

/// <summary>
/// PrintX Orders -&gt; PrintY Jobs: a paid print order to produce. Published through the outbox in the same
/// transaction that records the payment. PrintY honours the quote if it was valid at <see cref="SubmittedAt"/>.
/// </summary>
public sealed record PrintOrderSubmitted : IIntegrationEvent
{
    public const string MessageType = "printorders.submitted.v1";

    public required Guid EventId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>PrintX's reference for the order. PrintY acknowledges and ignores a second submission with the same value.</summary>
    public required Guid OrderRef { get; init; }

    /// <summary>The customer's Keycloak <c>sub</c>. PrintY uses it for pool-access checks (ADR 0007).</summary>
    public required string CustomerSubject { get; init; }

    /// <summary>PrintY's reference for the printer pool, from the quote.</summary>
    public required Guid PoolRef { get; init; }

    /// <summary>PrintY's reference for the quote. The price lives there, not in this message.</summary>
    public required Guid QuoteRef { get; init; }

    public required DateTimeOffset SubmittedAt { get; init; }

    public required IReadOnlyList<PrintOrderItem> Items { get; init; }
}
