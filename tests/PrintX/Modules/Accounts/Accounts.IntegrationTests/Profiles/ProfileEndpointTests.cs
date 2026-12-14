using System.Net;
using System.Net.Http.Json;
using Accounts.Domain.Profiles;

namespace Accounts.IntegrationTests.Profiles;

/// <summary><c>/api/v1/accounts/profile</c> on the real host and database.</summary>
public sealed class ProfileEndpointTests(AccountsApiFactory api)
{
    private const string Path = "/api/v1/accounts/profile";

    [Fact]
    public async Task The_first_read_creates_the_profile_with_the_name_from_the_token()
    {
        var token = api.Token(Guid.NewGuid(), name: "Ann Lee", preferredUsername: "ann");

        var profile = await Get(token);

        Assert.Equal("Ann Lee", profile.DisplayName);
        Assert.Equal(profile.CreatedAt, profile.UpdatedAt);
        Assert.Equal(profile, await Get(token));
    }

    [Fact]
    public async Task Concurrent_first_reads_all_return_200_with_the_same_profile()
    {
        var token = api.Token(Guid.NewGuid(), name: "Ann Lee");

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.SendAsync(new(HttpMethod.Get, Path), token)));

        try
        {
            Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<ProfileBody>(TestContext.Current.CancellationToken)));
            Assert.All(bodies, b => Assert.Equal(bodies[0], b));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task The_default_name_is_the_username_when_the_token_has_no_name()
    {
        Assert.Equal("ann", (await Get(api.Token(Guid.NewGuid(), preferredUsername: "ann"))).DisplayName);
    }

    [Fact]
    public async Task The_default_name_is_a_fallback_when_the_token_has_no_name_at_all()
    {
        Assert.Equal(UserProfile.FallbackDisplayName, (await Get(api.Token(Guid.NewGuid()))).DisplayName);
    }

    [Fact]
    public async Task Renaming_returns_the_trimmed_name_and_a_later_read_sees_it()
    {
        var token = api.Token(Guid.NewGuid(), name: "Ann Lee");
        var before = await Get(token);
        api.Advance(TimeSpan.FromMinutes(1));

        using var response = await Put(new { displayName = "  Annie  " }, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var renamed = await response.Content.ReadFromJsonAsync<ProfileBody>(TestContext.Current.CancellationToken);
        Assert.Equal("Annie", renamed!.DisplayName);
        Assert.Equal(before.CreatedAt, renamed.CreatedAt);
        Assert.True(renamed.UpdatedAt > before.UpdatedAt);
        Assert.Equal(renamed, await Get(token));
    }

    [Fact]
    public async Task Renaming_before_any_read_creates_the_profile()
    {
        var token = api.Token(Guid.NewGuid(), name: "Ann Lee");

        using var response = await Put(new { displayName = "Annie" }, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Annie", (await Get(token)).DisplayName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Renaming_to_a_blank_name_returns_400_problem_details(string name)
    {
        using var response = await Put(new { displayName = name }, api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Renaming_to_a_name_over_the_maximum_length_returns_400_and_changes_nothing()
    {
        var token = api.Token(Guid.NewGuid(), name: "Ann Lee");

        using var response = await Put(new { displayName = new string('a', UserProfile.DisplayNameMaxLength + 1) }, token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Ann Lee", (await Get(token)).DisplayName);
    }

    [Fact]
    public async Task Renaming_without_a_name_in_the_body_returns_400()
    {
        using var response = await Put(new { }, api.Token(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Two_users_have_separate_profiles()
    {
        var ann = api.Token(Guid.NewGuid(), name: "Ann");
        var bob = api.Token(Guid.NewGuid(), name: "Bob");
        await Get(ann);
        await Get(bob);

        using var renamed = await Put(new { displayName = "Annie" }, ann);

        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("Annie", (await Get(ann)).DisplayName);
        Assert.Equal("Bob", (await Get(bob)).DisplayName);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task Calls_without_a_token_return_401(string method)
    {
        using var request = new HttpRequestMessage(new(method), Path);
        if (method == "PUT")
        {
            request.Content = JsonContent.Create(new { displayName = "X" });
        }

        using var response = await api.SendAsync(request, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<ProfileBody> Get(string token)
    {
        using var response = await api.SendAsync(new(HttpMethod.Get, Path), token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProfileBody>(TestContext.Current.CancellationToken))!;
    }

    private Task<HttpResponseMessage> Put(object body, string token) =>
        api.SendAsync(new(HttpMethod.Put, Path) { Content = JsonContent.Create(body) }, token);

    private sealed record ProfileBody(string DisplayName, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
}
