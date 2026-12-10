using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Catalog.Application.Models;
using Catalog.Domain;

namespace Catalog.Application.Features.Models.ListModels;

public static class ListModelsHandler
{
    public static async Task<Result<PagedResponse<ModelResponse>>> HandleAsync(
        ListModelsQuery query,
        ICurrentUser currentUser,
        IModelReader models,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(models);

        if (currentUser.Subject is not { } ownerId)
        {
            return CatalogErrors.Unauthenticated;
        }

        return await models.ListAsync(ownerId, query.Page, query.PageSize, cancellationToken);
    }
}
