using Accounts.Domain;
using Accounts.Domain.Profiles;
using BuildingBlocks.Testing.Time;

namespace Accounts.UnitTests.Profiles;

public sealed class UserProfileTests
{
    private const string User = "c4a9e1d2-6b7f-4c38-8e05-9a1b2c3d4e5f";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_default_profile_takes_the_trimmed_token_name_and_the_current_time()
    {
        var profile = UserProfile.CreateDefault(User, "  Ann Lee ", _clock).Value;

        Assert.Equal((User, "Ann Lee", _clock.GetUtcNow(), _clock.GetUtcNow()), (profile.UserId, profile.DisplayName, profile.CreatedAt, profile.UpdatedAt));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_token_name_defaults_to_the_fallback(string? tokenName)
    {
        Assert.Equal(UserProfile.FallbackDisplayName, UserProfile.CreateDefault(User, tokenName, _clock).Value.DisplayName);
    }

    [Fact]
    public void A_token_name_over_the_maximum_length_is_cut_not_rejected()
    {
        var profile = UserProfile.CreateDefault(User, new string('a', UserProfile.DisplayNameMaxLength + 20), _clock).Value;

        Assert.Equal(UserProfile.DisplayNameMaxLength, profile.DisplayName.Length);
    }

    [Fact]
    public void Cutting_a_long_token_name_does_not_split_a_surrogate_pair()
    {
        var name = new string('a', UserProfile.DisplayNameMaxLength - 1) + "\U0001F600" + "tail";

        var profile = UserProfile.CreateDefault(User, name, _clock).Value;

        Assert.Equal(new string('a', UserProfile.DisplayNameMaxLength - 1), profile.DisplayName);
    }

    [Fact]
    public void A_default_name_is_stored_in_NFC()
    {
        Assert.Equal("Café", UserProfile.CreateDefault(User, "Café", _clock).Value.DisplayName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_profile_needs_a_user(string user)
    {
        Assert.Equal(AccountsErrors.UserInvalid, UserProfile.CreateDefault(user, "Ann", _clock).Error);
    }

    [Fact]
    public void A_user_id_over_the_column_size_is_invalid()
    {
        Assert.Equal(AccountsErrors.UserInvalid, UserProfile.CreateDefault(new string('u', UserProfile.UserIdMaxLength + 1), "Ann", _clock).Error);
    }

    [Fact]
    public void Renaming_trims_the_name_and_moves_the_update_time_only()
    {
        var profile = UserProfile.CreateDefault(User, "Ann", _clock).Value;
        var created = _clock.GetUtcNow();
        _clock.Advance(TimeSpan.FromMinutes(5));

        var result = profile.Rename("  Annie ", _clock);

        Assert.True(result.IsSuccess);
        Assert.Equal(("Annie", created, _clock.GetUtcNow()), (profile.DisplayName, profile.CreatedAt, profile.UpdatedAt));
    }

    [Fact]
    public void Renaming_to_the_same_name_changes_nothing()
    {
        var profile = UserProfile.CreateDefault(User, "Ann", _clock).Value;
        var updated = profile.UpdatedAt;
        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.True(profile.Rename(" Ann ", _clock).IsSuccess);

        Assert.Equal(updated, profile.UpdatedAt);
    }

    [Fact]
    public void Renaming_accepts_a_name_of_exactly_the_maximum_length()
    {
        var profile = UserProfile.CreateDefault(User, "Ann", _clock).Value;

        Assert.True(profile.Rename(new string('a', UserProfile.DisplayNameMaxLength), _clock).IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Renaming_to_a_blank_name_fails_and_keeps_the_name(string? name)
    {
        var profile = UserProfile.CreateDefault(User, "Ann", _clock).Value;

        Assert.Equal(AccountsErrors.DisplayNameInvalid, profile.Rename(name, _clock).Error);
        Assert.Equal("Ann", profile.DisplayName);
    }

    [Fact]
    public void Renaming_to_a_name_over_the_maximum_length_fails_and_keeps_the_name()
    {
        var profile = UserProfile.CreateDefault(User, "Ann", _clock).Value;

        Assert.Equal(AccountsErrors.DisplayNameInvalid, profile.Rename(new string('a', UserProfile.DisplayNameMaxLength + 1), _clock).Error);
        Assert.Equal("Ann", profile.DisplayName);
    }
}
