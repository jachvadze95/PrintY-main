using Catalog.Application.Models;
using Catalog.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure.Models;

/// <summary>Public so Wolverine generates a direct construction (no service location) for the handlers that use it.</summary>
public sealed class ModelReader(CatalogDbContext db) : IModelReader
{
    public async Task<ModelResponse?> GetAsync(ModelId id, string ownerId, CancellationToken cancellationToken)
    {
        var model = await db.Models.AsNoTracking()
            .Where(m => m.Id == id && m.OwnerId == ownerId)
            .SingleOrDefaultAsync(cancellationToken);
        return model is null ? null : ModelResponse.From(model);
    }

    public async Task<PagedResponse<ModelResponse>> ListAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var own = db.Models.AsNoTracking().Where(m => m.OwnerId == ownerId);
        var totalCount = await own.CountAsync(cancellationToken);
        var models = await own
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResponse<ModelResponse>([.. models.Select(ModelResponse.From)], page, pageSize, totalCount);
    }
}
