using Catalog.Application.Models;
using Catalog.Contracts;
using Catalog.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure.Models;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class ModelRepository(CatalogDbContext db) : IModelRepository
{
    public void Add(Model model) => db.Models.Add(model);

    public Task<Model?> GetOwnedAsync(ModelId id, string ownerId, CancellationToken cancellationToken) =>
        db.Models.Where(m => m.Id == id && m.OwnerId == ownerId).SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
