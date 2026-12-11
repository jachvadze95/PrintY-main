using Accounts.Application.Profiles;
using Accounts.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Accounts.Infrastructure.Profiles;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class ProfileRepository(AccountsDbContext db) : IProfileRepository
{
    public async Task<UserProfile?> GetAsync(string userId, CancellationToken cancellationToken) =>
        await db.Profiles.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);

    public async Task AddIfMissingAsync(UserProfile profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        // Inserted at once, not at save: a concurrent first request that inserted the same user first is a no-op, not a
        // primary key violation. Runs in the handler's transaction.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO accounts.profiles (user_id, display_name, created_at, updated_at)
            VALUES ({profile.UserId}, {profile.DisplayName}, {profile.CreatedAt}, {profile.UpdatedAt})
            ON CONFLICT (user_id) DO NOTHING
            """,
            cancellationToken);
    }
}
