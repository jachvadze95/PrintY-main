namespace BuildingBlocks.Infrastructure.Auth;

/// <summary>Claim names of Keycloak access tokens, as issued (inbound claim mapping is off).</summary>
public static class KeycloakClaimTypes
{
    /// <summary>Stable id of the user or service account. The only claim that identifies a user in logs.</summary>
    public const string Subject = "sub";

    /// <summary>The client the token was issued to.</summary>
    public const string AuthorizedParty = "azp";

    /// <summary>Present only on service-account (client credentials) tokens.</summary>
    public const string ClientId = "client_id";

    /// <summary>JSON object <c>{"roles":[...]}</c> with the realm roles.</summary>
    public const string RealmAccess = "realm_access";
}
