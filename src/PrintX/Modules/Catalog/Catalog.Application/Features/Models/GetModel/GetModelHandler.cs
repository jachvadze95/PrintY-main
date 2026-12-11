using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Catalog.Application.Models;
using Catalog.Domain;

namespace Catalog.Application.Features.Models.GetModel;

public static class GetModelHandler
{
    public static async Task<Result<ModelResponse>> HandleAsync(
        GetModelQuery query,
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

        // The reader filters by owner: a model of another user is the same not-found as a missing one.
        return await models.GetAsync(query.ModelId, ownerId, cancellationToken) is { } model
            ? model
            : CatalogErrors.ModelNotFound;
    }
}
