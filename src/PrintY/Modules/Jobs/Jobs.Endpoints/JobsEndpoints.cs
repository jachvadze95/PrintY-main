using Microsoft.AspNetCore.Routing;

namespace Jobs.Endpoints;

public static class JobsEndpoints
{
    /// <summary>
    /// Maps the Jobs module's <c>/api/v1/...</c> groups. None yet: print jobs arrive in #193. Each group declares
    /// its authorization (docs/standards/api.md).
    /// </summary>
    public static IEndpointRouteBuilder MapJobsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return endpoints;
    }
}
