namespace BuildingBlocks.Application.Security;

/// <summary>
/// The Keycloak realm roles of the <c>printverse</c> realm (ADR 0004, deploy/keycloak/printverse-realm.json).
/// Use these names in <c>RequireRole</c>, <c>RequiresAuthorization</c> and <c>ICurrentUser.IsInRole</c>, never string literals.
/// </summary>
public static class RealmRoles
{
    /// <summary>Every signed-up user (default role of the realm).</summary>
    public const string User = "user";

    /// <summary>PrintX user who publishes and sells models.</summary>
    public const string Creator = "creator";

    /// <summary>Administrator of PrintX or PrintY.</summary>
    public const string Admin = "admin";

    /// <summary>PrintY operator of printers and print jobs.</summary>
    public const string Operator = "operator";
}
