using System.Security.Claims;
using BuildingBlocks.Application.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace BuildingBlocks.Infrastructure.Auth;

/// <summary><c>GET /api/v1/me</c>: who the API thinks the caller is. The same on both product APIs.</summary>
public static class CurrentUserEndpoint
{
    public const string Path = "/api/v1/me";

    public static RouteHandlerBuilder MapCurrentUserEndpoint(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return endpoints.MapGet(Path, GetCurrentUser)
            .RequireAuthorization()
            .WithName("GetCurrentUser")
            .WithSummary("The caller's subject and realm roles.")
            .WithTags("Me")
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    /// <summary>The token's <c>sub</c> and realm roles (sorted), nothing else from the token; 401 for a token without a <c>sub</c>.</summary>
    internal static Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult> GetCurrentUser(ICurrentUser currentUser, ClaimsPrincipal user)
    {
        var subject = currentUser.Subject;
        if (string.IsNullOrWhiteSpace(subject))
        {
            return TypedResults.Unauthorized();
        }

        var roles = user.Identities
            .SelectMany(identity => identity.FindAll(identity.RoleClaimType))
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        return TypedResults.Ok(new CurrentUserResponse(subject, roles));
    }
}

/// <summary>The caller of <c>GET /api/v1/me</c>.</summary>
public sealed record CurrentUserResponse(string Subject, IReadOnlyList<string> Roles);
