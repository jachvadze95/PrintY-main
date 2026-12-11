using Microsoft.AspNetCore.Routing;

namespace Catalog.Endpoints;

public static class CatalogEndpoints
{
    /// <summary>
    /// Maps the Catalog module's <c>/api/v1/...</c> groups. Each group declares its authorization
    /// (docs/standards/api.md).
    /// </summary>
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapModelEndpoints();
        return endpoints;
    }
}
