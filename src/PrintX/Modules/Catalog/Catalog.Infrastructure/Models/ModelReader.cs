using Catalog.Application.Models;
using Catalog.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure.Models;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class ModelReader(CatalogDbContext db) : IModelReader
{
    public async Task<ModelResponse?> GetAsync(ModelId id, string ownerId, CancellationToken cancellationToken) =>
        await db.Models.AsNoTracking()
            .Where(m => m.Id == id && m.OwnerId == ownerId)
            .Select(m => new ModelResponse(m.Id, m.Name, m.Description, m.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResponse<ModelResponse>> ListAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var own = db.Models.AsNoTracking().Where(m => m.OwnerId == ownerId);
        var totalCount = await own.CountAsync(cancellationToken);
        var items = await own
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new ModelResponse(m.Id, m.Name, m.Description, m.CreatedAt))
            .ToListAsync(cancellationToken);
        return new PagedResponse<ModelResponse>(items, page, pageSize, totalCount);
    }
}
