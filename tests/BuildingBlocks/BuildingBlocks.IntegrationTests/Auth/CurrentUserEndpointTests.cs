using System.Net;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Testing.Auth;

namespace BuildingBlocks.IntegrationTests.Auth;

/// <summary><c>GET /api/v1/me</c> (<c>MapCurrentUserEndpoint</c>), shared by the product APIs.</summary>
public sealed class CurrentUserEndpointTests : IAsyncLifetime
{
    private const string Subject = "0b6f8e4c-2d1a-4f7e-9c3b-5a6d7e8f9a0b";

    private AuthTestHost _host = null!;

    public async ValueTask InitializeAsync() => _host = await AuthTestHost.StartAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    [Fact]
    public async Task Request_without_a_token_is_unauthorized()
    {
        using var response = await _host.GetAsync(CurrentUserEndpoint.Path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Caller_gets_only_the_subject_and_the_sorted_realm_roles()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            Subject = Subject,
            Roles = [RealmRoles.User, RealmRoles.PrintXAdmin],
            Claims = new Dictionary<string, object> { ["email"] = "someone@example.com", ["name"] = "Someone" },
        });

        using var response = await _host.GetAsync(CurrentUserEndpoint.Path, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $$"""{"subject":"{{Subject}}","roles":["{{RealmRoles.PrintXAdmin}}","{{RealmRoles.User}}"]}""",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Token_without_a_subject_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            Claims = new Dictionary<string, object> { ["sub"] = "" },
        });

        using var response = await _host.GetAsync(CurrentUserEndpoint.Path, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
