using BuildingBlocks.Domain.Results;

namespace BuildingBlocks.Application.Storage;

/// <summary>Expected failures of <see cref="IFileStorage"/>.</summary>
public static class FileStorageErrors
{
    public static Error InvalidKey(string reason) =>
        Error.Validation("FileStorage.InvalidKey", $"The storage key is invalid: {reason}");

    public static Error NotFound(string key) =>
        Error.NotFound("FileStorage.NotFound", $"No file is stored under key '{key}'.");

    public static Error KeyConflict(string key) =>
        Error.Conflict("FileStorage.KeyConflict", $"Key '{key}' collides with an existing key that is a prefix folder of it, or the other way round.");
}
