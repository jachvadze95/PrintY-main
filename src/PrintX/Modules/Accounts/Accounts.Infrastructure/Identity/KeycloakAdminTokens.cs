using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Accounts.Application.Identity;
using Microsoft.Extensions.Options;

namespace Accounts.Infrastructure.Identity;

/// <summary>
/// The service-account access token of PrintX.Api, shared by all requests and cached until
/// <see cref="Margin"/> before it expires. One request fetches at a time.
/// </summary>
public sealed class KeycloakAdminTokens(IOptions<KeycloakAdminOptions> options, TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _token;
    private DateTimeOffset _expires;

    /// <summary>The cached token, or a fresh one when there is none, it is about to expire or <paramref name="rejected"/> was refused.</summary>
    public async Task<string> GetAsync(HttpClient http, string? rejected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && _token != rejected && clock.GetUtcNow() < _expires - Margin)
            {
                return _token;
            }

            var settings = options.Value;
            using var request = new HttpRequestMessage(HttpMethod.Post, $"realms/{Uri.EscapeDataString(settings.Realm)}/protocol/openid-connect/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = settings.ClientId,
                    ["client_secret"] = settings.ClientSecret!,
                }),
            };

            using var response = await http.SendAsync(request, cancellationToken);
            if ((int)response.StatusCode >= 500)
            {
                throw new IdentityProviderUnavailableException($"Keycloak answered the token request with {(int)response.StatusCode}.");
            }

            if (!response.IsSuccessStatusCode)
            {
                // 400/401: the client, its secret or the realm is wrong. Only the status is reported, never the request.
                throw new InvalidOperationException($"Keycloak refused the printx-accounts token request with {(int)response.StatusCode}; check the client and its secret.");
            }

            var body = await response.Content.ReadFromJsonAsync<TokenBody>(cancellationToken)
                ?? throw new InvalidOperationException("Keycloak answered the token request without a body.");
            _token = body.AccessToken;
            _expires = clock.GetUtcNow().AddSeconds(body.ExpiresIn);
            return _token;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private sealed record TokenBody(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
