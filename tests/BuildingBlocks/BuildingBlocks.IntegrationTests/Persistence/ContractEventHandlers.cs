using BuildingBlocks.IntegrationTests.Gadgets;
using Contracts.PrintOrders.V1;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>Publishes a <c>src/Contracts</c> event from a module handler's transaction, so it goes through the outbox.</summary>
public sealed record PublishIntegrationSample(object Event);

public static class PublishIntegrationSampleHandler
{
    public static object Handle(PublishIntegrationSample command, WidgetsDbContext db)
    {
        ArgumentNullException.ThrowIfNull(command);
        db.Widgets.Add(new Widget(Guid.CreateVersion7(), "publisher"));
        return command.Event;
    }
}

public static class WidgetsPrintJobStatusChangedHandler
{
    /// <summary>The widgets side of an integration event's fan-out; the gadgets module has the other handler.</summary>
    public static void Handle(PrintJobStatusChanged message) => ContractEventLog.Received.Enqueue(("widgets", message));
}

public static class WidgetsPrintOrderSubmittedHandler
{
    public static void Handle(PrintOrderSubmitted message) => ContractEventLog.Received.Enqueue(("widgets", message));
}

public static class WidgetsPrintOrderRejectedHandler
{
    /// <summary>The widgets side of a rejection, which succeeds while the gadgets handler fails (#182).</summary>
    public static void Handle(PrintOrderRejected message) => ContractEventLog.Received.Enqueue(("widgets", message));
}
