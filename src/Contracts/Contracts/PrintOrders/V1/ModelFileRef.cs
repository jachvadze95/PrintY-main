namespace Contracts.PrintOrders.V1;

/// <summary>Where PrintY fetches the model file of an item. The file itself never travels in a message.</summary>
public sealed record ModelFileRef
{
    /// <summary>
    /// Absolute HTTPS URL. When it carries no signature, PrintY fetches it with its Keycloak service token
    /// (scope <c>printx.print-files.read</c>), checks <see cref="SizeBytes"/> and <see cref="Sha256"/>, and
    /// copies the file into its own storage.
    /// </summary>
    public required Uri DownloadUrl { get; init; }

    /// <summary>SHA-256 of the file content, lowercase hex.</summary>
    public required string Sha256 { get; init; }

    public required long SizeBytes { get; init; }

    /// <summary>One of <see cref="ModelFileFormats"/>.</summary>
    public required string Format { get; init; }

    public required string FileName { get; init; }
}
