using Accounts.Domain.Profiles;
using BuildingBlocks.Domain.Results;

namespace Accounts.Application.Profiles;

/// <summary>The create-if-missing step every profile use case starts with.</summary>
internal static class ProfileProvisioner
{
    /// <summary>
    /// The user's profile, tracked for changes. A user without one gets it created, the display name from
    /// <paramref name="tokenName"/>; with a concurrent first request, the profile of whichever insert won.
    /// </summary>
    public static async Task<Result<UserProfile>> GetOrCreateAsync(
        string userId,
        string? tokenName,
        IProfileRepository profiles,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (await profiles.GetAsync(userId, cancellationToken) is { } existing)
        {
            return existing;
        }

        var created = UserProfile.CreateDefault(userId, tokenName, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        await profiles.AddIfMissingAsync(created.Value, cancellationToken);

        // Read back: the stored profile is the winner of a concurrent insert, and the one the handler's save tracks.
        return await profiles.GetAsync(userId, cancellationToken) ?? created.Value;
    }
}
