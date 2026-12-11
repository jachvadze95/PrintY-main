using Accounts.Domain.Profiles;

namespace Accounts.Application.Profiles;

/// <summary>The caller's profile. The user is always the caller, so the id is not part of the response.</summary>
public sealed record ProfileResponse(string DisplayName, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static ProfileResponse From(UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new(profile.DisplayName, profile.CreatedAt, profile.UpdatedAt);
    }
}
