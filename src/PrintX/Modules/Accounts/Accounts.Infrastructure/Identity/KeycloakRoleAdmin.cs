using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Accounts.Application.Identity;
using Accounts.Domain;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Accounts.Infrastructure.Identity;

/// <summary>
/// <see cref="IIdentityRoleAdmin"/> over the Keycloak admin API. <c>POST /admin/realms/{realm}/users/{id}/role-mappings/realm</c>
/// is a no-op when the user has the role, so the call is idempotent and safe to retry. Only the <c>creator</c> role is
/// supported: its id is pinned in the options.
/// </summary>
public sealed partial class KeycloakRoleAdmin(
    HttpClient http,
    KeycloakAdminTokens tokens,
    IOptions<KeycloakAdminOptions> options,
    ILogger<KeycloakRoleAdmin> logger) : IIdentityRoleAdmin
{
    public async Task<Result> AssignRealmRoleAsync(string subject, string role, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        var settings = options.Value;
        if (role != RealmRoles.Creator)
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "Only the creator role can be assigned.");
        }

        if (string.IsNullOrWhiteSpace(settings.ClientSecret) || http.BaseAddress is null)
        {
            Misconfigured(logger, "the client secret or the Keycloak address is not set");
            throw new InvalidOperationException("Keycloak admin access is not configured.");
        }

        try
        {
            var (response, token) = await SendAsync(subject, settings, rejected: null, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // The cached token was revoked or the realm keys rotated: fetch a new one, once.
                response.Dispose();
                (response, _) = await SendAsync(subject, settings, rejected: token, cancellationToken);
            }

            using (response)
            {
                return await ToResultAsync(response, cancellationToken);
            }
        }
        catch (Exception ex) when (KeycloakOutage.Is(ex, cancellationToken))
        {
            throw new IdentityProviderUnavailableException("Keycloak could not be reached or did not answer in time.", ex);
        }
    }

    private async Task<(HttpResponseMessage Response, string Token)> SendAsync(string subject, KeycloakAdminOptions settings, string? rejected, CancellationToken cancellationToken)
    {
        var token = await tokens.GetAsync(http, rejected, cancellationToken);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"admin/realms/{Uri.EscapeDataString(settings.Realm)}/users/{Uri.EscapeDataString(subject)}/role-mappings/realm")
        {
            Content = JsonContent.Create(new[] { new RoleBody(settings.CreatorRoleId, RealmRoles.Creator) }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await http.SendAsync(request, cancellationToken), token);
    }

    private async Task<Result> ToResultAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;
        if (response.IsSuccessStatusCode)
        {
            return Result.Success();
        }

        if (status >= 500)
        {
            ServerError(logger, status);
            throw new IdentityProviderUnavailableException($"Keycloak answered with {status}.");
        }

        var error = await ReadErrorAsync(response, cancellationToken);

        // 404 is the user: Keycloak's message text is not a stable contract, so it is not matched. A wrong pinned role id is a
        // 404 too; it is logged here, and the real-Keycloak test fails first if the export and the options disagree.
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            NotFound(logger, error);
            return AccountsErrors.UserNotFound;
        }

        // 400, 401 after the retry or 403: the client, its permissions, the role id or the realm is wrong.
        Misconfigured(logger, $"Keycloak answered {status} ({error})");
        throw new InvalidOperationException($"Keycloak refused the role assignment with {status}.");
    }

    // Keycloak's {"error": "User not found"} or {"errorMessage": "..."}: a short text, never a token or secret.
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ErrorBody>(cancellationToken);
            var text = body?.Error ?? body?.ErrorMessage ?? string.Empty;
            return text.Length > 100 ? text[..100] : text;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
        catch (NotSupportedException)
        {
            return string.Empty;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Keycloak admin access is misconfigured: {Reason}")]
    private static partial void Misconfigured(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Keycloak answered the role assignment with 404 ({Error}); treated as an unknown user")]
    private static partial void NotFound(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Keycloak answered the role assignment with {Status}")]
    private static partial void ServerError(ILogger logger, int status);

    private sealed record RoleBody(string Id, string Name);

    private sealed record ErrorBody(string? Error, string? ErrorMessage);
}
