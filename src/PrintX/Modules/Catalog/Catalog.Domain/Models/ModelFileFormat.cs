namespace Catalog.Domain.Models;

/// <summary>The file formats a model file may have (owner decision on #16). Printing is STL only until #230.</summary>
public enum ModelFileFormat
{
    Stl = 1,
    ThreeMf = 2,
    Obj = 3,
}

public static class ModelFileFormats
{
    /// <summary>The format named by the extension of <paramref name="fileName"/> (case-insensitive), or <see langword="null"/> when it is not allowed.</summary>
    public static ModelFileFormat? FromFileName(string? fileName) =>
        string.IsNullOrEmpty(fileName)
            ? null
            : Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".stl" => ModelFileFormat.Stl,
                ".3mf" => ModelFileFormat.ThreeMf,
                ".obj" => ModelFileFormat.Obj,
                _ => null,
            };

    /// <summary>The lower-case extension without the dot: <c>stl</c>, <c>3mf</c> or <c>obj</c>. Used for storage keys and responses.</summary>
    public static string Extension(this ModelFileFormat format) => format switch
    {
        ModelFileFormat.Stl => "stl",
        ModelFileFormat.ThreeMf => "3mf",
        ModelFileFormat.Obj => "obj",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown model file format."),
    };
}
