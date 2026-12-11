using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Accounts.Endpoints;

public static class AccountsEndpoints
{
    /// <summary>The route group of the Accounts module's endpoints.</summary>
    public const string Prefix = "/api/v1/accounts";

    /// <summary>
    /// Maps the Accounts module's endpoint group and its slices' routes. Each slice declares its authorization
    /// (docs/standards/api.md); the group also requires an authenticated user, so a route added without a declaration is
    /// not anonymous.
    /// </summary>
    public static RouteGroupBuilder MapAccountsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup(Prefix).WithTags("Accounts");
        group.RequireAuthorization();
        group.MapProfileEndpoints();
        return group;
    }
}
