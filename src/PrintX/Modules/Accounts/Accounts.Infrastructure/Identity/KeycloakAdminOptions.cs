namespace Accounts.Infrastructure.Identity;

/// <summary>
/// The service-account client PrintX.Api uses to give users realm roles in Keycloak (ADR 0004 amendment). Bound from
/// <c>Keycloak:Admin</c>. The secret comes from the environment only (<c>Keycloak__Admin__ClientSecret</c>), never from a
/// committed file.
/// </summary>
public sealed class KeycloakAdminOptions
{
    public const string SectionName = "Keycloak:Admin";

    /// <summary>The id the realm export pins for the <c>creator</c> realm role.</summary>
    public const string DefaultCreatorRoleId = "b6d3c1a2-5f47-4e8b-9a10-2c7e4d8f1a36";

    /// <summary>The client of the realm export that holds only the <c>manage-users</c> admin role.</summary>
    public string ClientId { get; set; } = "printx-accounts";

    public string? ClientSecret { get; set; }

    /// <summary>
    /// The id of the <c>creator</c> realm role. Pinned in the realm export so the adapter needs no role lookup (which
    /// would need <c>view-realm</c> on the service account). Keycloak checks that id and name match.
    /// </summary>
    public string CreatorRoleId { get; set; } = DefaultCreatorRoleId;

    public string Realm { get; set; } = "printverse";

    /// <summary>Keycloak's base URL; set from the configured authority or the AppHost reference when empty.</summary>
    public string? BaseUrl { get; set; }
}
