using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.Application.Storage;

/// <summary>
/// Port for stored files (models, thumbnails, G-code, uploads), ADR 0014. Works on streams and opaque
/// keys such as <c>catalog/models/{id}/v1.stl</c>, never on file paths. Keys must satisfy
/// <see cref="FileStorageKey"/>; an invalid key is a <see cref="ErrorType.Validation"/> failure.
/// </summary>
public interface IFileStorage
{
    /// <summary>
    /// Stores <paramref name="content"/> under <paramref name="key"/>, replacing any existing file. Readers never see a partial file.
    /// Fails with <see cref="FileStorageErrors.KeyConflict"/> when a key such as <c>a</c> and a key under it such as
    /// <c>a/b</c> would both exist; deleting the last key under <c>a/</c> frees <c>a</c> again.
    /// </summary>
    Task<Result> SaveAsync(string key, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens the file for reading. The caller disposes the stream. Fails with <see cref="FileStorageErrors.NotFound"/> when missing.</summary>
    Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken);

    Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken);

    /// <summary>Deletes the file. Deleting a missing file succeeds, so retried handlers stay idempotent.</summary>
    Task<Result> DeleteAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// Keys that start with <paramref name="prefix"/> (plain string prefix, as in object stores), in ordinal order.
    /// An empty prefix lists everything.
    /// </summary>
    Task<Result<IReadOnlyList<string>>> ListAsync(string prefix, CancellationToken cancellationToken);
}
