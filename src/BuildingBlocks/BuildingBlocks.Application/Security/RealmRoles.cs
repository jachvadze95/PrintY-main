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

    /// <summary>
    /// Administrator of PrintX. Grants nothing in PrintY: a PrintY admin endpoint requires <see cref="PrintYAdmin"/>.
    /// </summary>
    public const string PrintXAdmin = "printx-admin";

    /// <summary>
    /// Administrator of PrintY. Grants nothing in PrintX. This is the realm role, not the Keycloak client
    /// <c>printy-admin</c> (the PrintY admin SPA), which only shares its name.
    /// </summary>
    public const string PrintYAdmin = "printy-admin";

    /// <summary>PrintY operator of printers and print jobs.</summary>
    public const string Operator = "operator";
}
