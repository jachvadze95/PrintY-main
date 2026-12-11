using Accounts.Application.Profiles;
using Accounts.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;

namespace Accounts.Application.Features.Profile.GetProfile;

public static class GetProfileHandler
{
    public static async Task<Result<ProfileResponse>> HandleAsync(
        GetProfileQuery query,
        ICurrentUser currentUser,
        IProfileRepository profiles,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(profiles);

        if (currentUser.Subject is not { } userId)
        {
            return AccountsErrors.Unauthenticated;
        }

        var profile = await ProfileProvisioner.GetOrCreateAsync(userId, currentUser.Name, profiles, clock, cancellationToken);
        return profile.IsFailure ? profile.Error : ProfileResponse.From(profile.Value);
    }
}
