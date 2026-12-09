namespace Fleet.Contracts;

/// <summary>
/// In-process query for other PrintY modules: does the site exist, and which organization owns it. Send it with
/// <c>IMessageBus.InvokeAsync&lt;Result&lt;SiteSummary&gt;&gt;</c>; a missing site is the failure
/// <c>Fleet.Site.NotFound</c>. It checks no role: the calling module has authorized its own request and checks
/// ownership with the returned <see cref="SiteSummary.OrganizationId"/>.
/// </summary>
public sealed record FindSite(SiteId SiteId);

/// <summary>The answer to <see cref="FindSite"/>.</summary>
public sealed record SiteSummary(SiteId Id, OrganizationId OrganizationId, string Name);
