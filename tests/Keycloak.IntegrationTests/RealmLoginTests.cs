using System.Net;
using System.Text.Json.Nodes;

namespace Keycloak.IntegrationTests;

/// <summary>
/// The realm export against a real Keycloak and a real login (ADR 0004, ADR 0019): the claims the API hosts rely on, and the
/// real <c>PrintX.Api</c> accepting or rejecting those tokens. Needs Docker.
/// </summary>
public sealed class RealmLoginTests(KeycloakApiFixture keycloak)
{
    private const string MePath = "/api/v1/me";

    [Fact]
    public async Task The_web_token_has_the_printx_api_audience_and_the_user_role()
    {
        var user = await keycloak.CreateUserAsync();

        var token = await keycloak.SignInAsync(user, "openid");

        var claims = Tokens.Claims(token["access_token"]!.GetValue<string>());
        Assert.Contains("printx-api", Tokens.Audiences(claims));
        Assert.Contains("user", Tokens.RealmRoles(claims));
        Assert.Equal(keycloak.Authority, claims["iss"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_web_login_gives_a_normal_refresh_token_not_an_offline_one()
    {
        var user = await keycloak.CreateUserAsync();

        var token = await keycloak.SignInAsync(user, "openid");

        var refresh = Tokens.Claims(token["refresh_token"]!.GetValue<string>());
        Assert.True(Tokens.Type(refresh) == "Refresh", $"Expected a Refresh token, got: {Tokens.Describe(refresh)}");
    }

    [Fact]
    public async Task Asking_for_offline_access_never_gives_an_offline_token()
    {
        // The realm export leaves offline_access out of the client's scopes (#72). Keycloak 26.8 refuses the request with
        // invalid_scope; a version that ignores the scope instead must still issue no offline token.
        var user = await keycloak.CreateUserAsync();

        var (error, token) = await keycloak.TrySignInAsync(user, "openid offline_access");

        if (token is null)
        {
            Assert.Equal("invalid_scope", error);
            return;
        }

        Assert.DoesNotContain("offline_access", token["scope"]!.GetValue<string>().Split(' '));
        Assert.Equal("Refresh", Tokens.Type(Tokens.Claims(token["refresh_token"]!.GetValue<string>())));
    }

    [Fact]
    public async Task The_agent_token_has_the_printy_api_audience()
    {
        var token = await keycloak.AgentTokenAsync();

        var claims = Tokens.Claims(token["access_token"]!.GetValue<string>());
        Assert.Contains("printy-api", Tokens.Audiences(claims));
        Assert.DoesNotContain("printx-api", Tokens.Audiences(claims));
    }

    [Fact]
    public async Task PrintX_api_accepts_the_web_token()
    {
        var user = await keycloak.CreateUserAsync();
        var token = await keycloak.SignInAsync(user, "openid");

        using var response = await keycloak.GetApiAsync(MePath, token["access_token"]!.GetValue<string>());

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode} {body}");
        var me = JsonNode.Parse(body)!;
        Assert.Equal(Tokens.Claims(token["access_token"]!.GetValue<string>())["sub"]!.GetValue<string>(), me["subject"]!.GetValue<string>());
        Assert.Contains("user", me["roles"]!.AsArray().Select(r => r!.GetValue<string>()));
    }

    [Fact]
    public async Task PrintX_api_rejects_a_real_token_without_the_printx_api_audience()
    {
        var agent = await keycloak.AgentTokenAsync();

        using var response = await keycloak.GetApiAsync(MePath, agent["access_token"]!.GetValue<string>());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PrintX_api_rejects_a_request_without_a_token()
    {
        using var response = await keycloak.GetApiAsync(MePath, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
