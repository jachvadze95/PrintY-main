using Accounts.Application.Profiles;
using Accounts.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Accounts.Infrastructure.Profiles;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class ProfileRepository(AccountsDbContext db) : IProfileRepository
{
    public async Task<UserProfile?> GetAsync(string userId, CancellationToken cancellationToken) =>
        await db.Profiles.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);

    public void Add(UserProfile profile) => db.Profiles.Add(profile);
}
