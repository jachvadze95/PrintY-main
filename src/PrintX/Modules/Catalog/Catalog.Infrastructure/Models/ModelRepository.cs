using Catalog.Application.Models;
using Catalog.Domain.Models;

namespace Catalog.Infrastructure.Models;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class ModelRepository(CatalogDbContext db) : IModelRepository
{
    public void Add(Model model) => db.Models.Add(model);
}
