using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;

namespace PrintY.SlicerWorker.UnitTests.TestSupport;

/// <summary>Delegates to <paramref name="inner"/> and runs <see cref="BeforeSave"/> first, e.g. to change a file after the slicer checked it.</summary>
public sealed class HookedFileStorage(IFileStorage inner) : IFileStorage
{
    public Action? BeforeSave { get; set; }

    public Task<Result> SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        BeforeSave?.Invoke();
        return inner.SaveAsync(key, content, cancellationToken);
    }

    public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken) => inner.OpenReadAsync(key, cancellationToken);

    public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken) => inner.ExistsAsync(key, cancellationToken);

    public Task<Result> DeleteAsync(string key, CancellationToken cancellationToken) => inner.DeleteAsync(key, cancellationToken);

    public Task<Result<IReadOnlyList<string>>> ListAsync(string prefix, CancellationToken cancellationToken) => inner.ListAsync(prefix, cancellationToken);
}
