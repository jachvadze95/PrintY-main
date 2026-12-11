using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;
using Catalog.Application.Models;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.Application.Features.Models.UploadModelFile;

public static class UploadModelFileHandler
{
    /// <summary>
    /// Order matters (docs/standards/security.md): the owner and the one-file rule are checked before any byte of the
    /// body is read; the extension is checked before storing; the content streams into storage under a generated key
    /// while its size, signature and hash are taken; anything that fails afterwards removes the stored object again.
    /// </summary>
    public static async Task<Result<ModelResponse>> HandleAsync(
        UploadModelFileCommand command,
        ICurrentUser currentUser,
        IModelRepository models,
        IFileStorage storage,
        ModelFileUploadOptions options,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(options);

        if (currentUser.Subject is not { } ownerId)
        {
            return CatalogErrors.Unauthenticated;
        }

        // Another user's model is the same not-found as a missing one.
        if (await models.GetOwnedAsync(command.ModelId, ownerId, cancellationToken) is not { } model)
        {
            return CatalogErrors.ModelNotFound;
        }

        if (model.File is not null)
        {
            return CatalogErrors.ModelFileAlreadyExists;
        }

        var opened = await command.OpenAsync(cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        var upload = opened.Value;
        var fileName = ModelFile.SanitizeFileName(upload.FileName);
        if (ModelFileFormats.FromFileName(fileName) is not { } format)
        {
            return CatalogErrors.ModelFileFormatUnsupported;
        }

        // The key is built from ids and the format only; no part of the client's name reaches storage.
        var key = $"catalog/models/{model.Id.Value:N}/{Guid.NewGuid():N}.{format.Extension()}";

        try
        {
            var stored = await StoreAndCheckAsync(upload.Content, key, format, storage, options, cancellationToken);
            if (stored.IsFailure)
            {
                await RemoveAsync(storage, key);
                return stored.Error;
            }

            var file = ModelFile.Create(key, fileName, format, stored.Value.Length, stored.Value.Sha256, clock);
            if (file.IsFailure)
            {
                await RemoveAsync(storage, key);
                return file.Error;
            }

            var attached = model.AttachFile(file.Value);
            if (attached.IsFailure)
            {
                await RemoveAsync(storage, key);
                return attached.Error;
            }

            if (!await models.TrySaveAsync(cancellationToken))
            {
                // Another upload won the race for this model.
                await RemoveAsync(storage, key);
                return CatalogErrors.ModelFileAlreadyExists;
            }
        }
        catch
        {
            // The record was not saved (or the upload was cut): do not leave the object behind.
            await RemoveAsync(storage, key);
            throw;
        }

        return ModelResponse.From(model);
    }

    private static async Task<Result<(long Length, string Sha256)>> StoreAndCheckAsync(
        Stream content, string key, ModelFileFormat format, IFileStorage storage, ModelFileUploadOptions options, CancellationToken cancellationToken)
    {
        using var inspector = new ModelFileInspector(format);
        await using var source = new InspectingStream(content, inspector, options.MaxSizeBytes);

        var saved = await storage.SaveAsync(key, source, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        if (source.Exceeded)
        {
            return CatalogErrors.ModelFileTooLarge;
        }

        var complete = inspector.Complete();
        if (complete.IsFailure)
        {
            return complete.Error;
        }

        if (format == ModelFileFormat.ThreeMf)
        {
            var read = await storage.OpenReadAsync(key, cancellationToken);
            if (read.IsFailure)
            {
                return read.Error;
            }

            await using var stored = read.Value;
            if (!ModelFileInspector.HasThreeMfModelEntry(stored))
            {
                return CatalogErrors.ModelFileContentMismatch(format);
            }
        }

        return (inspector.Length, inspector.Sha256Hex());
    }

    // Best effort, and never cancelled: a failed or cancelled upload must still clean up.
    private static async Task RemoveAsync(IFileStorage storage, string key) =>
        _ = await storage.DeleteAsync(key, CancellationToken.None);
}
