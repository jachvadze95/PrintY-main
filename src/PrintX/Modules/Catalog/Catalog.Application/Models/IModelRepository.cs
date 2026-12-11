using Catalog.Contracts;
using Catalog.Domain.Models;

namespace Catalog.Application.Models;

/// <summary>
/// Adds and loads <see cref="Model"/> aggregates for commands. Handlers do not save: the transaction middleware saves
/// and commits after a successful Result, and rolls back after a failed one. The one exception is
/// <see cref="TrySaveAsync"/>, for a handler that must know the record is stored before it keeps an uploaded file.
/// </summary>
public interface IModelRepository
{
    void Add(Model model);

    /// <summary>The tracked model, or <see langword="null"/> when it does not exist or belongs to another user.</summary>
    Task<Model?> GetOwnedAsync(ModelId id, string ownerId, CancellationToken cancellationToken);

    /// <summary>Saves pending changes now (inside the handler's transaction). <see langword="false"/> when another request changed the model first.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
