using BuildingBlocks.Domain.Results;
using Catalog.Domain.Models;

namespace Catalog.Domain;

/// <summary>The Catalog module's expected failures; the code is the ProblemDetails <c>code</c>.</summary>
public static class CatalogErrors
{
    public static readonly Error ModelNameInvalid = Error.Validation(
        "Catalog.Model.NameInvalid", $"A name is required and at most {Model.NameMaxLength} characters long after trimming.");

    public static readonly Error ModelDescriptionInvalid = Error.Validation(
        "Catalog.Model.DescriptionInvalid", $"A description is at most {Model.DescriptionMaxLength} characters long after trimming.");

    public static readonly Error ModelOwnerInvalid = Error.Validation(
        "Catalog.Model.OwnerInvalid", "A model needs an owner.");

    /// <summary>Also the answer for another user's model, so its existence does not leak.</summary>
    public static readonly Error ModelNotFound = Error.NotFound(
        "Catalog.Model.NotFound", "The model does not exist.");

    /// <summary>The authorization middleware stops anonymous callers first; handlers still do not rely on it for the owner.</summary>
    public static readonly Error Unauthenticated = Error.Unauthorized(
        "Catalog.Unauthenticated", "Authentication is required.");
}
