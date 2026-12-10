using System.Collections.Concurrent;
using Contracts.PrintOrders.V1;

namespace BuildingBlocks.IntegrationTests.Gadgets;

/// <summary>Every <c>src/Contracts</c> event a test module's handler received, as deserialized, with the module's name.</summary>
public static class ContractEventLog
{
    public static ConcurrentQueue<(string Module, object Message)> Received { get; } = new();

    /// <summary>Events whose failing gadgets handler has been "fixed": it handles them instead of throwing.</summary>
    public static ConcurrentDictionary<Guid, bool> Repaired { get; } = new();

    /// <summary>How many times the failing gadgets handler ran for each event, retries included.</summary>
    public static ConcurrentDictionary<Guid, int> Attempts { get; } = new();
}

public static class GadgetsPrintJobStatusChangedHandler
{
    /// <summary>The gadgets side of an integration event's fan-out; the widgets module has the other handler.</summary>
    public static void Handle(PrintJobStatusChanged message) => ContractEventLog.Received.Enqueue(("gadgets", message));
}

public static class GadgetsPrintOrderRejectedHandler
{
    /// <summary>A handler that always fails until its event is repaired, for the dead-letter tests (#182).</summary>
    public static void Handle(PrintOrderRejected message)
    {
        ArgumentNullException.ThrowIfNull(message);
        ContractEventLog.Attempts.AddOrUpdate(message.EventId, 1, (_, attempts) => attempts + 1);
        if (!ContractEventLog.Repaired.ContainsKey(message.EventId))
        {
            throw new InvalidOperationException($"Gadgets cannot handle rejection {message.EventId} yet.");
        }

        ContractEventLog.Received.Enqueue(("gadgets", message));
    }
}
