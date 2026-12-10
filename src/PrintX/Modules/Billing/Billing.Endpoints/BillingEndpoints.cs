using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Billing.Endpoints;

public static class BillingEndpoints
{
    /// <summary>The route group of the Billing module's endpoints.</summary>
    public const string Prefix = "/api/v1/billing";

    /// <summary>
    /// Maps the Billing module's endpoint group. It has no endpoints yet; each slice maps its own route on the group
    /// and still declares its authorization (docs/standards/api.md). The group requires an authenticated user, so a
    /// route added without a declaration is not anonymous.
    /// </summary>
    public static RouteGroupBuilder MapBillingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup(Prefix).WithTags("Billing");
        group.RequireAuthorization();
        return group;
    }
}
