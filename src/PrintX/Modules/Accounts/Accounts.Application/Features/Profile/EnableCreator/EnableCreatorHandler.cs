using Accounts.Application.Identity;
using Accounts.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;

namespace Accounts.Application.Features.Profile.EnableCreator;

public static class EnableCreatorHandler
{
    public static async Task<Result<CreatorResponse>> HandleAsync(
        EnableCreatorCommand command,
        ICurrentUser currentUser,
        IIdentityRoleAdmin roles,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(roles);

        if (currentUser.Subject is not { } userId)
        {
            return AccountsErrors.Unauthenticated;
        }

        // The token already has the role: nothing to change, no call to the identity provider.
        if (currentUser.IsInRole(RealmRoles.Creator))
        {
            return new CreatorResponse(Creator: true, SessionRefreshRequired: false);
        }

        var assigned = await roles.AssignRealmRoleAsync(userId, RealmRoles.Creator, cancellationToken);
        return assigned.IsFailure ? assigned.Error : new CreatorResponse(Creator: true, SessionRefreshRequired: true);
    }
}
