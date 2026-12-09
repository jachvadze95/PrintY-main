namespace Fleet.Domain;

/// <summary>The rule for organization and site names: trimmed, required, at most <see cref="MaxLength"/> characters.</summary>
public static class Names
{
    public const int MaxLength = 200;

    /// <summary>The trimmed name, or <see langword="null"/> when it is empty or too long.</summary>
    public static string? Normalize(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength ? null : trimmed;
    }
}
