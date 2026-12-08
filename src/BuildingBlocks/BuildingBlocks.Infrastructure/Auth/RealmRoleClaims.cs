using System.Security.Claims;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BuildingBlocks.Infrastructure.Auth;

/// <summary>
/// Turns the Keycloak <c>realm_access.roles</c> claim into role claims, so <c>RequireRole</c> and
/// <c>ClaimsPrincipal.IsInRole</c> work. Role claims that came in the token any other way are dropped:
/// realm roles are the only source of roles. Only a JSON-object <c>realm_access</c> claim counts, not a string that looks like one.
/// </summary>
public static class RealmRoleClaims
{
    public static void Map(ClaimsIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        foreach (var claim in identity.FindAll(identity.RoleClaimType).ToList())
        {
            identity.TryRemoveClaim(claim);
        }

        var realmAccessClaims = identity.FindAll(KeycloakClaimTypes.RealmAccess)
            .Where(claim => claim.ValueType == JsonClaimValueTypes.Json)
            .ToList();
        foreach (var realmAccess in realmAccessClaims)
        {
            foreach (var role in ReadRoles(realmAccess.Value))
            {
                identity.AddClaim(new Claim(identity.RoleClaimType, role, ClaimValueTypes.String, realmAccess.Issuer));
            }
        }
    }

    private static List<string> ReadRoles(string realmAccessJson)
    {
        try
        {
            using var document = JsonDocument.Parse(realmAccessJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("roles", out var roles)
                || roles.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return roles.EnumerateArray()
                .Where(role => role.ValueKind == JsonValueKind.String)
                .Select(role => role.GetString()!)
                .Where(role => !string.IsNullOrWhiteSpace(role))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
