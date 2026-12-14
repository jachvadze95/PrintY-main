using Accounts.Application.Profiles;
using Accounts.Domain;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;

namespace Accounts.Application.Features.Profile.UpdateProfile;

public static class UpdateProfileHandler
{
    public static async Task<Result<ProfileResponse>> HandleAsync(
        UpdateProfileCommand command,
        ICurrentUser currentUser,
        IProfileRepository profiles,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(profiles);

        if (currentUser.Subject is not { } userId)
        {
            return AccountsErrors.Unauthenticated;
        }

        // A user who renames before reading has no profile yet: it is created first, as on a read.
        var found = await ProfileProvisioner.GetOrCreateAsync(userId, currentUser.Name, profiles, clock, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var profile = found.Value;
        var renamed = profile.Rename(command.DisplayName, clock);
        if (renamed.IsFailure)
        {
            return renamed.Error;
        }

        return ProfileResponse.From(profile);
    }
}
