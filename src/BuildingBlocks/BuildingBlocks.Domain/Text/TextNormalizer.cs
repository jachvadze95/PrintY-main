using System.Text;

namespace BuildingBlocks.Domain.Text;

/// <summary>
/// The rule for names and short text fields: Unicode NFC, trimmed, required, at most a given length. NFC makes text
/// typed with combining marks equal to its precomposed form, so comparisons and unique indexes see one spelling.
/// </summary>
public static class TextNormalizer
{
    /// <summary>
    /// The text in NFC and trimmed, or <see langword="null"/> when it is missing, blank, longer than
    /// <paramref name="maxLength"/> characters or not valid Unicode.
    /// </summary>
    public static string? Normalize(string? text, int maxLength)
    {
        if (text is null)
        {
            return null;
        }

        string composed;
        try
        {
            composed = text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Invalid UTF-16, for example a lone surrogate: not text.
            return null;
        }

        var trimmed = composed.Trim();
        return trimmed.Length == 0 || trimmed.Length > maxLength ? null : trimmed;
    }
}
