using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Security;

namespace Accounts.IntegrationTests.Profiles;

/// <summary><c>POST /api/v1/accounts/profile/creator</c> on the real host and database, with a fake identity provider.</summary>
public sealed class CreatorEndpointTests(AccountsApiFactory api)
{
    private const string Path = "/api/v1/accounts/profile/creator";

    [Fact]
    public async Task Enabling_assigns_the_creator_role_and_asks_for_a_session_refresh()
    {
        var user = Guid.NewGuid();

        using var response = await Post(api.Token(user, name: "Ann"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.True(body.GetProperty("creator").GetBoolean());
        Assert.True(body.GetProperty("sessionRefreshRequired").GetBoolean());
        Assert.True(api.Roles.Has(user, RealmRoles.Creator));
    }

    [Fact]
    public async Task Enabling_again_before_the_token_refreshes_succeeds_the_same_way()
    {
        var token = api.Token(Guid.NewGuid());

        using var first = await Post(token);
        using var second = await Post(token);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(
            await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_token_that_has_the_role_returns_no_refresh_and_makes_no_call()
    {
        var user = Guid.NewGuid();

        using var response = await Post(api.Token(user, extraRoles: RealmRoles.Creator));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.True(body.GetProperty("creator").GetBoolean());
        Assert.False(body.GetProperty("sessionRefreshRequired").GetBoolean());
        Assert.Equal(0, api.Roles.Calls(user, RealmRoles.Creator));
    }

    [Fact]
    public async Task Enabling_gives_the_role_to_the_caller_only()
    {
        var ann = Guid.NewGuid();
        var bob = Guid.NewGuid();

        using var response = await Post(api.Token(ann));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(api.Roles.Has(ann, RealmRoles.Creator));
        Assert.False(api.Roles.Has(bob, RealmRoles.Creator));
    }

    [Fact]
    public async Task A_user_the_identity_provider_does_not_know_returns_404_problem_details()
    {
        var user = Guid.NewGuid();
        api.Roles.ForgetUser(user);

        using var response = await Post(api.Token(user));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_unreachable_identity_provider_returns_503_with_retry_after()
    {
        var user = Guid.NewGuid();
        api.Roles.FailFor(user);

        using var response = await Post(api.Token(user));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(response.Headers.RetryAfter);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("Accounts.IdentityProvider.Unavailable", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Enabling_without_a_token_returns_401()
    {
        using var response = await api.SendAsync(new(HttpMethod.Post, Path), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<HttpResponseMessage> Post(string token) => api.SendAsync(new(HttpMethod.Post, Path), token);
}
