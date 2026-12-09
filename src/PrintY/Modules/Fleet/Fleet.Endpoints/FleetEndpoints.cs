using Microsoft.AspNetCore.Routing;

namespace Fleet.Endpoints;

public static class FleetEndpoints
{
    /// <summary>Maps the Fleet module's <c>/api/v1/...</c> groups. Each group declares its authorization (docs/standards/api.md).</summary>
    public static IEndpointRouteBuilder MapFleetEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapOrganizationEndpoints();
        endpoints.MapPrinterEndpoints();
        return endpoints;
    }
}
