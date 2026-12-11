using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Domain.Text;
using Catalog.Contracts;

namespace Catalog.Domain.Models;

/// <summary>
/// A 3D model record of one user: metadata only. Files and versions come with later slices.
/// </summary>
public sealed class Model
{
    public const int NameMaxLength = 120;

    public const int DescriptionMaxLength = 2000;

    /// <summary>The column size of the owner: the Keycloak <c>sub</c> claim, a UUID text.</summary>
    public const int OwnerMaxLength = 64;

    private Model()
    {
        OwnerId = null!;
        Name = null!;
    }

    private Model(ModelId id, string ownerId, string name, string? description, DateTimeOffset createdAt)
    {
        Id = id;
        OwnerId = ownerId;
        Name = name;
        Description = description;
        CreatedAt = createdAt;
    }

    public ModelId Id { get; private set; }

    /// <summary>The user who owns the model: the Keycloak <c>sub</c> claim of the creator.</summary>
    public string OwnerId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    /// <summary>When the model was created, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The model's one file, or <see langword="null"/> before an upload. Replacing and versions come later.</summary>
    public ModelFile? File { get; private set; }

    /// <summary>Attaches the file. A model has one file: a second one is a conflict.</summary>
    public Result AttachFile(ModelFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (File is not null)
        {
            return CatalogErrors.ModelFileAlreadyExists;
        }

        File = file;
        return Result.Success();
    }

    /// <summary>
    /// A new model. Name and description are put in NFC and trimmed (<see cref="TextNormalizer"/>); the name is required,
    /// a blank description becomes <see langword="null"/>.
    /// </summary>
    public static Result<Model> Create(string ownerId, string? name, string? description, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (string.IsNullOrWhiteSpace(ownerId) || ownerId.Length > OwnerMaxLength)
        {
            return CatalogErrors.ModelOwnerInvalid;
        }

        var normalizedName = TextNormalizer.Normalize(name, NameMaxLength);
        if (normalizedName is null)
        {
            return CatalogErrors.ModelNameInvalid;
        }

        string? normalizedDescription = null;
        if (!string.IsNullOrWhiteSpace(description))
        {
            normalizedDescription = TextNormalizer.Normalize(description, DescriptionMaxLength);
            if (normalizedDescription is null)
            {
                return CatalogErrors.ModelDescriptionInvalid;
            }
        }

        return new Model(StronglyTypedId.New<ModelId>(clock), ownerId, normalizedName, normalizedDescription, clock.GetUtcNow());
    }
}
