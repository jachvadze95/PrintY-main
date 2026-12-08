using System.ComponentModel.DataAnnotations;

namespace BuildingBlocks.Infrastructure.Storage;

/// <summary>The <c>FileStorage</c> configuration section (ADR 0014).</summary>
public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>Which adapter backs <see cref="Application.Storage.IFileStorage"/>. Known values: <see cref="FileStorageProviders"/>.</summary>
    public string Provider { get; set; } = FileStorageProviders.Local;
}

/// <summary>Known values of <see cref="FileStorageOptions.Provider"/>.</summary>
public static class FileStorageProviders
{
    public const string Local = "Local";
}

/// <summary>The <c>FileStorage:Local</c> configuration section.</summary>
public sealed class LocalFileStorageOptions
{
    public const string SectionName = "FileStorage:Local";

    /// <summary>
    /// Absolute directory under which every file is stored, not a filesystem root. Created on first write.
    /// Only the service should be able to write to it (see <see cref="LocalDiskFileStorage"/> on links).
    /// </summary>
    [Required]
    public string RootPath { get; set; } = string.Empty;
}
