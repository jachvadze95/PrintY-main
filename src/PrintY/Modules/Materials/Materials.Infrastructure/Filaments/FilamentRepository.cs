using Materials.Application.Filaments;
using Materials.Contracts;
using Materials.Domain.Filaments;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Filaments;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class FilamentRepository(MaterialsDbContext db) : IFilamentRepository
{
    public void Add(Filament filament) => db.Filaments.Add(filament);

    public Task<Filament?> GetAsync(FilamentId id, CancellationToken cancellationToken) =>
        db.Filaments.SingleOrDefaultAsync(f => f.Id == id, cancellationToken);
}
