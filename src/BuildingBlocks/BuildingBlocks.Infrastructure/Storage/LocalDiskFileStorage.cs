using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// <see cref="IFileStorage"/> on the host's disk under one root directory (ADR 0014). A key maps to
/// <c>{root}/{key}</c>. Keys are checked twice: by <see cref="FileStorageKey"/> (no <c>..</c>, no rooted
/// or absolute keys, no <c>\</c> or <c>:</c>), then the resolved full path must still lie under the root.
/// Writes go to a temp file in the target folder and are moved into place, so readers never see a partial file.
/// Deleting a key also removes the folders it leaves empty, up to but not including the root.
/// <para>
/// Symbolic links and junctions: the API never creates them, and listing does not follow them. Links that
/// already exist inside the root are followed by save, open, exists and delete, so the root must be writable
/// only by the service; anything placed inside it by an operator is an operator concern. A delete through a link
/// removes the file but leaves every folder in place, so it never removes a folder outside the root. Links are
/// checked before the folders are removed, not atomically with it: a link created inside the root by another writer
/// between the two steps is out of scope, because only the service writes to the root.
/// </para>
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
        if (!IsValidRoot(rootPath))
        {
            throw new ArgumentException("The storage root must be an absolute path and not a filesystem root.", nameof(rootPath));
        }

        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        _rootWithSeparator = _root + Path.DirectorySeparatorChar;
    }

    /// <summary>A root must be absolute and must not be a filesystem root such as <c>/</c> or <c>C:\</c>.</summary>
    internal static bool IsValidRoot(string? rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Path.IsPathFullyQualified(rootPath))
        {
            return false;
        }

        var fullPath = Path.GetFullPath(rootPath);
        return !string.Equals(Path.GetPathRoot(fullPath), fullPath, _pathComparison);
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
        if (HasConflict(path))
        {
            return FileStorageErrors.KeyConflict(key);
        }

        try
        {
            await WriteAtomicallyAsync(path, content, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && HasConflict(path))
        {
            // A concurrent save created "a" while this one wrote "a/b", or the other way round.
            return FileStorageErrors.KeyConflict(key);
        }

        return Result.Success();
    }

    private static async Task WriteAtomicallyAsync(string path, Stream content, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(path)!;
        var tempPath = Path.Combine(directory, $"{TempFilePrefix}{Guid.NewGuid():N}.tmp");
        try
        {
            var stream = CreateTempFile(directory, tempPath);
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
            TryDeleteFile(tempPath);
        }
    }

    private static FileStream CreateTempFile(string directory, string tempPath)
    {
        Directory.CreateDirectory(directory);
        try
        {
            return OpenTempFile(tempPath);
        }
        catch (DirectoryNotFoundException)
        {
            // A concurrent delete pruned the (then empty) folder between create and open; nothing was read yet, so retry once.
            Directory.CreateDirectory(directory);
            return OpenTempFile(tempPath);
        }
    }

    private static FileStream OpenTempFile(string tempPath) =>
        new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true);

    // Cleanup must never replace the exception (or cancellation) that is already propagating.
    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover temp file is harmless: its name is never a valid key, so listing skips it.
        }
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
            // FileShare.Delete lets a delete remove the file while it is being read, as on Linux. On Windows,
            // replacing an open file through a save still fails with an exception (MoveFileEx limitation).
            Stream stream = new FileStream(resolved.Value, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 81920, useAsync: true);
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

        // Also on a retried delete, so a crash between the two steps cannot leave empty folders behind.
        PruneEmptyFolders(resolved.Value);
        return Task.FromResult(Result.Success());
    }

    /// <summary>
    /// Removes the folders above <paramref name="path"/> that are now empty, up to but not including the root,
    /// so a freed folder name can be used as a key again (as the in-memory fake does).
    /// Skipped entirely when any folder between the key and the root is a symbolic link or junction: the folders
    /// below it may lie outside the root. Stops quietly at the first folder that is not empty or is in use by a
    /// concurrent save.
    /// </summary>
    private void PruneEmptyFolders(string path)
    {
        var folders = FoldersBetweenKeyAndRoot(path);
        if (folders.Any(IsLink))
        {
            return;
        }

        foreach (var folder in folders)
        {
            try
            {
                Directory.Delete(folder, recursive: false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return;
            }
        }
    }

    // Deepest first, e.g. "{root}/a/b" then "{root}/a" for key "a/b/c.bin".
    private List<string> FoldersBetweenKeyAndRoot(string path)
    {
        var folders = new List<string>();
        for (var folder = Path.GetDirectoryName(path); folder is not null && IsUnderRoot(folder); folder = Path.GetDirectoryName(folder))
        {
            folders.Add(folder);
        }

        return folders;
    }

    private static bool IsLink(string folder)
    {
        try
        {
            return File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // A missing folder is not a link; deleting it later fails quietly.
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cannot tell whether it is a link, so count it as one: cleanup is skipped and the delete still succeeds.
            return true;
        }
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

    // On disk, "a/b" cannot exist next to a file "a", nor a file "a" next to a folder "a".
    private bool HasConflict(string path) => Directory.Exists(path) || AncestorIsFile(path);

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
