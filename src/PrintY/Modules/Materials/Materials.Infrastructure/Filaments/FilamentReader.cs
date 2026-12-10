using Materials.Application.Filaments;
using Materials.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Filaments;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class FilamentReader(MaterialsDbContext db) : IFilamentReader
{
    /// <summary>
    /// The response is every column of the row, so the final projection maps it through <see cref="FilamentResponse.From"/>:
    /// one mapping, and the Fleet ID conversion stays in Application.
    /// </summary>
    public Task<FilamentResponse?> GetAsync(FilamentId id, CancellationToken cancellationToken) =>
        db.Filaments.AsNoTracking()
            .Where(f => f.Id == id)
            .Select(f => FilamentResponse.From(f))
            .SingleOrDefaultAsync(cancellationToken);
}
