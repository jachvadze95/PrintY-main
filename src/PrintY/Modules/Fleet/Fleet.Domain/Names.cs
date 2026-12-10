using BuildingBlocks.Domain.Text;

namespace Fleet.Domain;

/// <summary>
/// The rule for Fleet's names and text fields (organizations, sites, printers): <see cref="TextNormalizer"/> (NFC,
/// trimmed, required), at most <see cref="MaxLength"/> characters unless the field says otherwise.
/// </summary>
public static class Names
{
    public const int MaxLength = 200;

    /// <summary>The name in NFC and trimmed, or <see langword="null"/> when it is empty, too long or not valid Unicode.</summary>
    public static string? Normalize(string? name) => Normalize(name, MaxLength);

    /// <summary>As <see cref="Normalize(string?)"/>, with at most <paramref name="maxLength"/> characters.</summary>
    public static string? Normalize(string? name, int maxLength) => TextNormalizer.Normalize(name, maxLength);
}
