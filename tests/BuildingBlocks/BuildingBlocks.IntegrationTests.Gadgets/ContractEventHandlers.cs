using System.Collections.Concurrent;
using Contracts.PrintOrders.V1;

namespace BuildingBlocks.IntegrationTests.Gadgets;

/// <summary>Every <c>src/Contracts</c> event a test module's handler received, as deserialized, with the module's name.</summary>
public static class ContractEventLog
{
    public static ConcurrentQueue<(string Module, object Message)> Received { get; } = new();
}

public static class GadgetsPrintJobStatusChangedHandler
{
    /// <summary>The gadgets side of an integration event's fan-out; the widgets module has the other handler.</summary>
    public static void Handle(PrintJobStatusChanged message) => ContractEventLog.Received.Enqueue(("gadgets", message));
}
