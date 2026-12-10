using Catalog.Domain.Models;

namespace Catalog.Application.Models;

/// <summary>
/// Adds <see cref="Model"/> aggregates for commands. Handlers never save: the transaction middleware saves and commits
/// after a successful Result, and rolls back after a failed one.
/// </summary>
public interface IModelRepository
{
    void Add(Model model);
}
