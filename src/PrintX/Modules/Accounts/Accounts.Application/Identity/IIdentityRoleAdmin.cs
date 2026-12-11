using BuildingBlocks.Domain.Results;

namespace Accounts.Application.Identity;

/// <summary>
/// Port to the identity provider's administration (Keycloak, ADR 0004): changes the realm roles of a user. Only Accounts
/// needs it, so it stays in this module (ADR 0011).
/// </summary>
public interface IIdentityRoleAdmin
{
    /// <summary>
    /// Gives the user the realm role. Idempotent: a user who has the role already is a success.
    /// A user the identity provider does not know fails with <see cref="Accounts.Domain.AccountsErrors.UserNotFound"/>.
    /// An unreachable or overloaded provider throws <see cref="IdentityProviderUnavailableException"/> (an outage is an
    /// exception, not an error; coding.md rule 6).
    /// </summary>
    Task<Result> AssignRealmRoleAsync(string subject, string role, CancellationToken cancellationToken);
}
