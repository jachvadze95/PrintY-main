using Accounts.Domain.Profiles;

namespace Accounts.Application.Profiles;

/// <summary>Port for changing profiles; the handler's transaction saves what it adds and changes.</summary>
public interface IProfileRepository
{
    /// <summary>The user's profile, tracked for changes, or <see langword="null"/> when there is none yet.</summary>
    Task<UserProfile?> GetAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the profile unless one exists for its user already, so two first requests of a new user both succeed;
    /// read it back with <see cref="GetAsync"/> to get the one that won.
    /// </summary>
    Task AddIfMissingAsync(UserProfile profile, CancellationToken cancellationToken);
}
