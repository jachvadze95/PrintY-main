namespace Fleet.Contracts;

/// <summary>
/// In-process query for other PrintY modules (Jobs, #86): does the printer exist, and where. Send it with
/// <c>IMessageBus.InvokeAsync&lt;Result&lt;PrinterSummary&gt;&gt;</c>; a missing printer is the failure
/// <c>Fleet.Printer.NotFound</c>. It checks no role: the calling module has authorized its own request and checks
/// ownership with the returned <see cref="PrinterSummary.OrganizationId"/>.
/// </summary>
public sealed record FindPrinter(PrinterId PrinterId);

public sealed record PrinterSummary(PrinterId Id, SiteId SiteId, OrganizationId OrganizationId);
