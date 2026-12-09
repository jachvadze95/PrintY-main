using System.Text;

namespace Fleet.Domain;

/// <summary>
/// The rule for organization and site names: Unicode NFC, trimmed, required, at most <see cref="MaxLength"/>
/// characters. NFC makes a name typed with combining marks equal to its precomposed form, so comparisons and the
/// database's unique index see one spelling.
/// </summary>
public static class Names
{
    public const int MaxLength = 200;

    /// <summary>The name in NFC and trimmed, or <see langword="null"/> when it is empty, too long or not valid Unicode.</summary>
    public static string? Normalize(string? name)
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
        return trimmed.Length is 0 or > MaxLength ? null : trimmed;
    }
}
