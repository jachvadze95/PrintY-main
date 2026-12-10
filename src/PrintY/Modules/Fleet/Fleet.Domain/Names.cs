using System.Text;

namespace Fleet.Domain;

/// <summary>
/// The rule for Fleet's names and text fields (organizations, sites, printers): Unicode NFC, trimmed, required, at
/// most <see cref="MaxLength"/> characters unless the field says otherwise. NFC makes text typed with combining marks
/// equal to its precomposed form, so comparisons and the database's unique indexes see one spelling.
/// </summary>
public static class Names
{
    public const int MaxLength = 200;

    /// <summary>The name in NFC and trimmed, or <see langword="null"/> when it is empty, too long or not valid Unicode.</summary>
    public static string? Normalize(string? name) => Normalize(name, MaxLength);

    /// <summary>As <see cref="Normalize(string?)"/>, with at most <paramref name="maxLength"/> characters.</summary>
    public static string? Normalize(string? name, int maxLength)
    {
        if (name is null)
        {
            return null;
        }

        string composed;
        try
        {
            composed = name.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Invalid UTF-16, for example a lone surrogate: not a name.
            return null;
        }

        var trimmed = composed.Trim();
        return trimmed.Length == 0 || trimmed.Length > maxLength ? null : trimmed;
    }
}
