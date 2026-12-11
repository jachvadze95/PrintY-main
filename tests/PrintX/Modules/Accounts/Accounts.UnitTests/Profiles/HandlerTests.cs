using Accounts.Application.Features.Profile.GetProfile;
using Accounts.Application.Features.Profile.UpdateProfile;
using Accounts.Application.Profiles;
using Accounts.Domain;
using Accounts.Domain.Profiles;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Testing.Time;

namespace Accounts.UnitTests.Profiles;

public sealed class HandlerTests
{
    private const string User = "user-1";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeProfiles _profiles = new();

    [Fact]
    public async Task The_first_read_adds_a_profile_named_from_the_token()
    {
        var result = await GetProfileHandler.HandleAsync(new(), new FakeUser(User, "Ann Lee"), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal("Ann Lee", result.Value.DisplayName);
        var added = Assert.Single(_profiles.Added);
        Assert.Equal((User, "Ann Lee"), (added.UserId, added.DisplayName));
    }

    [Fact]
    public async Task A_later_read_returns_the_existing_profile_and_adds_nothing()
    {
        _profiles.Existing = UserProfile.CreateDefault(User, "Ann", _clock).Value;

        var result = await GetProfileHandler.HandleAsync(new(), new FakeUser(User, "Other"), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal("Ann", result.Value.DisplayName);
        Assert.Empty(_profiles.Added);
        Assert.Equal(User, _profiles.AskedFor);
    }

    [Fact]
    public async Task Reading_without_a_caller_subject_fails_unauthenticated()
    {
        var result = await GetProfileHandler.HandleAsync(new(), new FakeUser(null, null), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(AccountsErrors.Unauthenticated, result.Error);
    }

    [Fact]
    public async Task Renaming_changes_the_callers_own_profile()
    {
        _profiles.Existing = UserProfile.CreateDefault(User, "Ann", _clock).Value;

        var result = await UpdateProfileHandler.HandleAsync(new("Annie"), new FakeUser(User, "Ann"), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal("Annie", result.Value.DisplayName);
        Assert.Equal("Annie", _profiles.Existing.DisplayName);
        Assert.Empty(_profiles.Added);
        Assert.Equal(User, _profiles.AskedFor);
    }

    [Fact]
    public async Task Renaming_without_a_profile_creates_it_first()
    {
        var result = await UpdateProfileHandler.HandleAsync(new("Annie"), new FakeUser(User, "Ann Lee"), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal("Annie", result.Value.DisplayName);
        Assert.Equal("Annie", Assert.Single(_profiles.Added).DisplayName);
    }

    [Fact]
    public async Task Renaming_to_an_invalid_name_fails_and_keeps_the_name()
    {
        _profiles.Existing = UserProfile.CreateDefault(User, "Ann", _clock).Value;

        var result = await UpdateProfileHandler.HandleAsync(new(" "), new FakeUser(User, "Ann"), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(AccountsErrors.DisplayNameInvalid, result.Error);
        Assert.Equal("Ann", _profiles.Existing.DisplayName);
    }

    [Fact]
    public async Task Renaming_without_a_caller_subject_fails_unauthenticated()
    {
        var result = await UpdateProfileHandler.HandleAsync(new("Annie"), new FakeUser(null, null), _profiles, _clock, TestContext.Current.CancellationToken);

        Assert.Equal(AccountsErrors.Unauthenticated, result.Error);
    }

    [Theory]
    [InlineData("Annie", true)]
    [InlineData("  Annie  ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void The_validator_requires_a_name(string name, bool valid)
    {
        Assert.Equal(valid, new UpdateProfileValidator().Validate(new UpdateProfileCommand(name)).IsValid);
    }

    [Fact]
    public void The_validator_limits_the_trimmed_length()
    {
        var validator = new UpdateProfileValidator();

        Assert.True(validator.Validate(new UpdateProfileCommand(" " + new string('a', UserProfile.DisplayNameMaxLength) + " ")).IsValid);
        var result = validator.Validate(new UpdateProfileCommand(new string('a', UserProfile.DisplayNameMaxLength + 1)));
        Assert.Equal(nameof(UpdateProfileCommand.DisplayName), Assert.Single(result.Errors).PropertyName);
    }

    private sealed class FakeUser(string? subject, string? name) : ICurrentUser
    {
        public bool IsAuthenticated => subject is not null;

        public string? Subject => subject;

        public string? Name => name;

        public bool IsInRole(string role) => false;
    }

    private sealed class FakeProfiles : IProfileRepository
    {
        public UserProfile? Existing { get; set; }

        public List<UserProfile> Added { get; } = [];

        public string? AskedFor { get; private set; }

        public Task<UserProfile?> GetAsync(string userId, CancellationToken cancellationToken)
        {
            AskedFor = userId;
            return Task.FromResult(Existing);
        }

        public Task AddIfMissingAsync(UserProfile profile, CancellationToken cancellationToken)
        {
            Added.Add(profile);
            Existing ??= profile;
            return Task.CompletedTask;
        }
    }
}
