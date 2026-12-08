using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// <see cref="IFileStorage"/> on the host's disk under one root directory (ADR 0014). A key maps to
/// <c>{root}/{key}</c>. Keys are checked twice: by <see cref="FileStorageKey"/> (no <c>..</c>, no rooted
/// or absolute keys, no <c>\</c> or <c>:</c>), then the resolved full path must still lie under the root.
/// Writes go to a temp file in the target folder and are moved into place, so readers never see a partial file.
/// </summary>
public sealed class LocalDiskFileStorage : IFileStorage
{
    private const string TempFilePrefix = ".upload-";

    private static readonly StringComparison _pathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _root;
    private readonly string _rootWithSeparator;

    public LocalDiskFileStorage(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        if (!Path.IsPathFullyQualified(rootPath))
        {
            throw new ArgumentException("The storage root must be an absolute path.", nameof(rootPath));
        }

        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        _rootWithSeparator = _root + Path.DirectorySeparatorChar;
    }

    public async Task<Result> SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var resolved = Resolve(key);
        if (resolved.IsFailure)
        {
            return resolved.Error;
        }

        var path = resolved.Value;
        if (Directory.Exists(path) || AncestorIsFile(path))
        {
            return FileStorageErrors.KeyConflict(key);
        }

        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);

        var tempPath = Path.Combine(directory, $"{TempFilePrefix}{Guid.NewGuid():N}.tmp");
        try
        {
            var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true);
            await using (stream)
            {
                await content.CopyToAsync(stream, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(tempPath);
        }

        return Result.Success();
    }

    public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolved = Resolve(key);
        if (resolved.IsFailure)
        {
            return Task.FromResult(Result.Failure<Stream>(resolved.Error));
        }

        if (!File.Exists(resolved.Value))
        {
            return Task.FromResult(Result.Failure<Stream>(FileStorageErrors.NotFound(key)));
        }

        try
        {
            Stream stream = new FileStream(resolved.Value, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);
            return Task.FromResult(Result.Success(stream));
        }
        catch (FileNotFoundException)
        {
            // Deleted between the check and the open.
            return Task.FromResult(Result.Failure<Stream>(FileStorageErrors.NotFound(key)));
        }
    }

    public Task<Result<bool>> ExistsAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolved = Resolve(key);
        return Task.FromResult(resolved.IsFailure
            ? Result.Failure<bool>(resolved.Error)
            : Result.Success(File.Exists(resolved.Value)));
    }

    public Task<Result> DeleteAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolved = Resolve(key);
        if (resolved.IsFailure)
        {
            return Task.FromResult<Result>(resolved.Error);
        }

        if (File.Exists(resolved.Value))
        {
            File.Delete(resolved.Value);
        }

        return Task.FromResult(Result.Success());
    }

    public Task<Result<IReadOnlyList<string>>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var valid = FileStorageKey.ValidatePrefix(prefix);
        if (valid.IsFailure)
        {
            return Task.FromResult(Result.Failure<IReadOnlyList<string>>(valid.Error));
        }

        // Only walk the deepest folder the prefix names, e.g. "catalog/models/" for "catalog/models/01".
        var folderEnd = prefix.LastIndexOf(FileStorageKey.Separator);
        var folder = folderEnd < 0 ? _root : ToFullPath(prefix[..folderEnd]);
        if (folderEnd >= 0 && !IsUnderRoot(folder))
        {
            return Task.FromResult(Result.Failure<IReadOnlyList<string>>(FileStorageErrors.InvalidKey("it resolves outside the storage root.")));
        }

        if (!Directory.Exists(folder))
        {
            return Task.FromResult(Result.Success<IReadOnlyList<string>>([]));
        }

        var enumeration = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
        };

        IReadOnlyList<string> keys = Directory.EnumerateFiles(folder, "*", enumeration)
            .Select(file => Path.GetRelativePath(_root, file).Replace(Path.DirectorySeparatorChar, FileStorageKey.Separator))
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal) && FileStorageKey.Validate(key).IsSuccess)
            .Order(StringComparer.Ordinal)
            .ToList();

        return Task.FromResult(Result.Success(keys));
    }

    private Result<string> Resolve(string key)
    {
        var valid = FileStorageKey.Validate(key);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        var path = ToFullPath(key);
        return IsUnderRoot(path)
            ? path
            : FileStorageErrors.InvalidKey("it resolves outside the storage root.");
    }

    private string ToFullPath(string relativeKey) =>
        Path.GetFullPath(Path.Join(_root, relativeKey.Replace(FileStorageKey.Separator, Path.DirectorySeparatorChar)));

    private bool IsUnderRoot(string fullPath) =>
        fullPath.StartsWith(_rootWithSeparator, _pathComparison) && fullPath.Length > _rootWithSeparator.Length;

    private bool AncestorIsFile(string path)
    {
        for (var parent = Path.GetDirectoryName(path); parent is not null && IsUnderRoot(parent); parent = Path.GetDirectoryName(parent))
        {
            if (File.Exists(parent))
            {
                return true;
            }
        }

        return false;
    }
}
