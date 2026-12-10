using Microsoft.AspNetCore.Routing;

namespace Materials.Endpoints;

public static class MaterialsEndpoints
{
    /// <summary>Maps the Materials module's <c>/api/v1/...</c> groups. Each group declares its authorization (docs/standards/api.md).</summary>
    public static IEndpointRouteBuilder MapMaterialsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapFilamentEndpoints();
        return endpoints;
    }
}
