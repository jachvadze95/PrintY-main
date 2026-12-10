using Materials.Contracts;
using Materials.Domain.Filaments;

namespace Materials.Application.Filaments;

/// <summary>
/// Adds and loads <see cref="Filament"/> aggregates for commands. Handlers never save: the transaction middleware saves
/// and commits after a successful Result, and rolls back after a failed one.
/// </summary>
public interface IFilamentRepository
{
    void Add(Filament filament);

    Task<Filament?> GetAsync(FilamentId id, CancellationToken cancellationToken);
}
