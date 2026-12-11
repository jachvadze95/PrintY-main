namespace Catalog.Application.Models;

/// <summary>The <c>Catalog:ModelFiles</c> configuration section.</summary>
public sealed class ModelFileUploadOptions
{
    public const string SectionName = "Catalog:ModelFiles";

    public const long DefaultMaxSizeBytes = 100L * 1024 * 1024;

    /// <summary>The largest model file accepted, enforced while the upload streams. Default 100 MB (owner decision on #16).</summary>
    public long MaxSizeBytes { get; set; } = DefaultMaxSizeBytes;
}
