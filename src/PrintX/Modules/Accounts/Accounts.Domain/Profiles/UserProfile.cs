using BuildingBlocks.Domain.Results;
using BuildingBlocks.Domain.Text;

namespace Accounts.Domain.Profiles;

/// <summary>
/// The PrintX profile of one signed-in user, keyed by the Keycloak subject. Holds the display name for now; the
/// creator opt-in and the avatar come with later slices.
/// </summary>
public sealed class UserProfile
{
    public const int DisplayNameMaxLength = 80;

    /// <summary>The display name of a user whose token carries no usable name.</summary>
    public const string FallbackDisplayName = "User";

    /// <summary>The column size of the user id: the Keycloak <c>sub</c> claim, a UUID text.</summary>
    public const int UserIdMaxLength = 64;

    private UserProfile()
    {
        UserId = null!;
        DisplayName = null!;
    }

    private UserProfile(string userId, string displayName, DateTimeOffset now)
    {
        UserId = userId;
        DisplayName = displayName;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>The user the profile belongs to: the Keycloak <c>sub</c> claim. The key.</summary>
    public string UserId { get; private set; }

    public string DisplayName { get; private set; }

    /// <summary>When the profile was created, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the profile last changed, in UTC.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// The profile a user gets on first read. The display name defaults to <paramref name="tokenName"/> (the token's name
    /// or username): put in NFC and trimmed, cut to <see cref="DisplayNameMaxLength"/> characters when longer; a missing
    /// or blank one becomes <see cref="FallbackDisplayName"/>.
    /// </summary>
    public static Result<UserProfile> CreateDefault(string userId, string? tokenName, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (string.IsNullOrWhiteSpace(userId) || userId.Length > UserIdMaxLength)
        {
            return AccountsErrors.UserInvalid;
        }

        return new UserProfile(userId, DefaultDisplayName(tokenName), clock.GetUtcNow());
    }

    /// <summary>
    /// Changes the display name: put in NFC and trimmed (<see cref="TextNormalizer"/>), required, at most
    /// <see cref="DisplayNameMaxLength"/> characters. A name equal to the current one changes nothing.
    /// </summary>
    public Result Rename(string? displayName, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        var normalized = TextNormalizer.Normalize(displayName, DisplayNameMaxLength);
        if (normalized is null)
        {
            return AccountsErrors.DisplayNameInvalid;
        }

        if (!string.Equals(normalized, DisplayName, StringComparison.Ordinal))
        {
            DisplayName = normalized;
            UpdatedAt = clock.GetUtcNow();
        }

        return Result.Success();
    }

    private static string DefaultDisplayName(string? tokenName)
    {
        // Normalize with room to spare, then cut: a long name is a default, not an error.
        var normalized = TextNormalizer.Normalize(tokenName, int.MaxValue);
        if (normalized is null)
        {
            return FallbackDisplayName;
        }

        if (normalized.Length <= DisplayNameMaxLength)
        {
            return normalized;
        }

        var end = DisplayNameMaxLength;
        if (char.IsHighSurrogate(normalized[end - 1]))
        {
            end--;
        }

        return normalized[..end].TrimEnd();
    }
}
