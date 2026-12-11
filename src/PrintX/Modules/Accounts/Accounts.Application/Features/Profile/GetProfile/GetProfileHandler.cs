using Accounts.Application.Profiles;
using Accounts.Domain;
using Accounts.Domain.Profiles;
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

        if (await profiles.GetAsync(userId, cancellationToken) is { } existing)
        {
            return ProfileResponse.From(existing);
        }

        var created = UserProfile.CreateDefault(userId, currentUser.Name, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        await profiles.AddIfMissingAsync(created.Value, cancellationToken);

        // Read back: with a concurrent first request, the profile of whichever insert won.
        var stored = await profiles.GetAsync(userId, cancellationToken);
        return stored is null ? ProfileResponse.From(created.Value) : ProfileResponse.From(stored);
    }
}
