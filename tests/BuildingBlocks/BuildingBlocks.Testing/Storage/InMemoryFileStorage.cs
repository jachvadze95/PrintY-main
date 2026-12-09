using System.Collections.Concurrent;
using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.Testing.Storage;

/// <summary>
/// In-memory fake of <see cref="IFileStorage"/> for tests (ADR 0014). Applies the same key rules and
/// failures as the real adapters; the shared contract tests in <c>BuildingBlocks.UnitTests</c> keep it faithful.
/// Lives in test support only, so production assemblies cannot select it; tests register it directly.
/// </summary>
public sealed class InMemoryFileStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _files = new(StringComparer.Ordinal);

    public async Task<Result> SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var valid = FileStorageKey.Validate(key);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (CollidesWithExistingKey(key))
        {
            return FileStorageErrors.KeyConflict(key);
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[key] = buffer.ToArray();
        return Result.Success();
    }

    public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = FileStorageKey.Validate(key);
        if (valid.IsFailure)
        {
            return Task.FromResult(Result.Failure<Stream>(valid.Error));
        }

        return Task.FromResult(_files.TryGetValue(key, out var bytes)
            ? Result.Success<Stream>(new MemoryStream(bytes, writable: false))
            : Result.Failure<Stream>(FileStorageErrors.NotFound(key)));
    }

    public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = FileStorageKey.Validate(key);
        return Task.FromResult(valid.IsFailure
            ? Result.Failure<bool>(valid.Error)
            : Result.Success(_files.ContainsKey(key)));
    }

    public Task<Result> DeleteAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = FileStorageKey.Validate(key);
        if (valid.IsSuccess)
        {
            _files.TryRemove(key, out _);
        }

        return Task.FromResult(valid);
    }

    public Task<Result<IReadOnlyList<string>>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = FileStorageKey.ValidatePrefix(prefix);
        if (valid.IsFailure)
        {
            return Task.FromResult(Result.Failure<IReadOnlyList<string>>(valid.Error));
        }

        IReadOnlyList<string> keys = _files.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        return Task.FromResult(Result.Success(keys));
    }

    // Mirrors a folder-based store: "a/b" cannot exist next to a file "a", nor "a" next to "a/b".
    private bool CollidesWithExistingKey(string key) =>
        _files.Keys.Any(existing =>
            existing.StartsWith(key + FileStorageKey.Separator, StringComparison.Ordinal)
            || key.StartsWith(existing + FileStorageKey.Separator, StringComparison.Ordinal));
}
