using Materials.Contracts;

namespace Materials.Application.Filaments;

/// <summary>Read-only projections of filament types for queries, untracked.</summary>
public interface IFilamentReader
{
    /// <summary>The filament type, or <see langword="null"/>. With Y1 (#24) only filaments of organizations the caller may see.</summary>
    Task<FilamentResponse?> GetAsync(FilamentId id, CancellationToken cancellationToken);
}
