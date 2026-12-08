using Microsoft.Extensions.Configuration;

namespace BuildingBlocks.Infrastructure.Auth;

/// <summary>
/// Where the API finds its token issuer. <see cref="Authority"/> is the realm URL; when it is not set, it is built from the
/// AppHost <c>keycloak</c> resource reference (<c>services:keycloak:https:0</c>, else <c>services:keycloak:http:0</c>)
/// and <see cref="Realm"/>.
/// </summary>
public sealed class KeycloakAuthenticationOptions
{
    public const string SectionName = "Keycloak";

    /// <summary>Clock skew allowed on token lifetime checks.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>Realm URL, for example <c>https://id.example.com/realms/printverse</c>.</summary>
    public string? Authority { get; set; }

    public string Realm { get; set; } = "printverse";

    /// <summary>Set from code by <c>AddKeycloakAuthentication</c>, never from configuration.</summary>
    public string Audience { get; internal set; } = string.Empty;

    internal static string? AuthorityFromServiceReference(IConfiguration configuration, string realm)
    {
        var baseUrl = configuration["services:keycloak:https:0"] ?? configuration["services:keycloak:http:0"];
        return string.IsNullOrWhiteSpace(baseUrl)
            ? null
            : $"{baseUrl.TrimEnd('/')}/realms/{Uri.EscapeDataString(realm)}";
    }

    internal static bool IsValidAuthority(string? authority) =>
        Uri.TryCreate(authority, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment);
}
