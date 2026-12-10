using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Marketplace.Endpoints;

public static class MarketplaceEndpoints
{
    /// <summary>The route group of the Marketplace module's endpoints.</summary>
    public const string Prefix = "/api/v1/marketplace";

    /// <summary>
    /// Maps the Marketplace module's endpoint group. It has no endpoints yet; each slice maps its own route on the group
    /// and still declares its authorization (docs/standards/api.md). The group requires an authenticated user, so a
    /// route added without a declaration is not anonymous.
    /// </summary>
    public static RouteGroupBuilder MapMarketplaceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup(Prefix).WithTags("Marketplace");
        group.RequireAuthorization();
        return group;
    }
}
