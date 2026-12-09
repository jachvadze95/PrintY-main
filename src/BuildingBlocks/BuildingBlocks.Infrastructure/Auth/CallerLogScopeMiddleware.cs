using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Infrastructure.Auth;

/// <summary>
/// Adds the caller to the log scope of the request: <c>CallerSubject</c> (<c>sub</c>) for users, <c>CallerClient</c>
/// (<c>azp</c>, else <c>client_id</c>) for service accounts. No other claim reaches logs: not the email, not the
/// <c>clientAddress</c> / <c>clientHost</c> of service-account tokens, never the token (docs/standards/security.md).
/// </summary>
internal sealed class CallerLogScopeMiddleware(RequestDelegate next, ILogger<CallerLogScopeMiddleware> logger)
{
    public const string CallerSubject = "CallerSubject";
    public const string CallerClient = "CallerClient";

    public async Task InvokeAsync(HttpContext context)
    {
        var caller = Describe(context.User);
        if (caller is null)
        {
            await next(context);
            return;
        }

        using (logger.BeginScope(caller))
        {
            await next(context);
        }
    }

    private static KeyValuePair<string, object>[]? Describe(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        // Keycloak puts client_id only on service-account tokens; azp is the same client there.
        var clientId = user.FindFirst(KeycloakClaimTypes.ClientId)?.Value;
        if (!string.IsNullOrEmpty(clientId))
        {
            var client = user.FindFirst(KeycloakClaimTypes.AuthorizedParty)?.Value is { Length: > 0 } azp ? azp : clientId;
            return [new(CallerClient, client)];
        }

        var subject = user.FindFirst(KeycloakClaimTypes.Subject)?.Value;
        return string.IsNullOrEmpty(subject) ? null : [new(CallerSubject, subject)];
    }
}
