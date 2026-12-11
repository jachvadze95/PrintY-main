using Catalog.Contracts;
using Catalog.Domain.Models;

namespace Catalog.Application.Models;

/// <summary>A model of the caller. The owner is always the caller, so it is not part of the response.</summary>
public sealed record ModelResponse(ModelId Id, string Name, string? Description, DateTimeOffset CreatedAt)
{
    public static ModelResponse From(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new(model.Id, model.Name, model.Description, model.CreatedAt);
    }
}
