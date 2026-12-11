using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Catalog.Application.Models;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.Application.Features.Models.CreateModel;

public static class CreateModelHandler
{
    public static Result<ModelResponse> Handle(
        CreateModelCommand command,
        ICurrentUser currentUser,
        IModelRepository models,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(models);

        if (currentUser.Subject is not { } ownerId)
        {
            return CatalogErrors.Unauthenticated;
        }

        var created = Model.Create(ownerId, command.Name, command.Description, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        models.Add(created.Value);
        return ModelResponse.From(created.Value);
    }
}
