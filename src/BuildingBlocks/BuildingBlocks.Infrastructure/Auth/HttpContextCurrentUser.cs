using System.Security.Claims;
using BuildingBlocks.Application.Messaging;
using Microsoft.AspNetCore.Http;

namespace BuildingBlocks.Infrastructure.Auth;

/// <summary><see cref="ICurrentUser"/> adapter over the authenticated user of the current HTTP request.</summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? AuthenticatedUser =>
        httpContextAccessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public bool IsAuthenticated => AuthenticatedUser is not null;

    public string? Subject => AuthenticatedUser?.FindFirst(KeycloakClaimTypes.Subject)?.Value;

    public string? Name =>
        FirstNonBlank(AuthenticatedUser?.FindFirst(KeycloakClaimTypes.Name)?.Value, AuthenticatedUser?.FindFirst(KeycloakClaimTypes.PreferredUsername)?.Value);

    public bool IsInRole(string role) => AuthenticatedUser?.IsInRole(role) == true;

    private static string? FirstNonBlank(string? first, string? second) =>
        !string.IsNullOrWhiteSpace(first) ? first : !string.IsNullOrWhiteSpace(second) ? second : null;
}
