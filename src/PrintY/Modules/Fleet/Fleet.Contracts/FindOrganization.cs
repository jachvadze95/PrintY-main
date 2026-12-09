namespace Fleet.Contracts;

/// <summary>
/// In-process query for other PrintY modules: does the organization exist, and what is it called. Send it with
/// <c>IMessageBus.InvokeAsync&lt;Result&lt;OrganizationSummary&gt;&gt;</c>; a missing organization is the failure
/// <c>Fleet.Organization.NotFound</c>. It checks no role: the calling module has authorized its own request.
/// </summary>
public sealed record FindOrganization(OrganizationId OrganizationId);

/// <summary>The answer to <see cref="FindOrganization"/>.</summary>
public sealed record OrganizationSummary(OrganizationId Id, string Name);
