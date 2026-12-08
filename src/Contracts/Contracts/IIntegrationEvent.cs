namespace Contracts;

/// <summary>
/// Common shape of every PrintX &lt;-&gt; PrintY event (ADR 0016). Every implementation is a sealed record
/// that also declares <c>public const string MessageType</c>, its stable wire name.
/// </summary>
public interface IIntegrationEvent
{
    /// <summary>Unique id of this publication (GUID v7). The consumer's inbox drops duplicates by it.</summary>
    Guid EventId { get; }

    /// <summary>When the producer recorded the event, in UTC.</summary>
    DateTimeOffset OccurredAt { get; }
}
