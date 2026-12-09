using System.Net;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Testing.Auth;

namespace BuildingBlocks.IntegrationTests.Auth;

/// <summary>
/// <c>AddKeycloakAuthentication</c> on a minimal in-memory host. Tokens come from <see cref="TestTokenIssuer"/>, whose
/// metadata and JWKS are served in process; no Keycloak, no network.
/// </summary>
public sealed class KeycloakAuthenticationTests : IAsyncLifetime
{
    private const string Subject = "0b6f8e4c-2d1a-4f7e-9c3b-5a6d7e8f9a0b";

    private AuthTestHost _host = null!;

    public async ValueTask InitializeAsync() => _host = await AuthTestHost.StartAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    [Fact]
    public async Task Request_without_a_token_is_unauthorized()
    {
        using var response = await _host.GetAsync("/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Valid_token_is_accepted_and_the_current_user_is_its_subject()
    {
        var token = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.User);

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Subject, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Token_for_another_audience_is_unauthorized()
    {
        var token = _host.Issuer.CreateUserToken(KeycloakAudiences.PrintYApi, Subject, RealmRoles.User);

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_from_another_issuer_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            Issuer = "https://evil.test/realms/printverse",
        });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_a_key_the_realm_does_not_publish_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience) { Signing = TestTokenSigning.ForeignKey });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Unsigned_token_with_alg_none_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience) { Signing = TestTokenSigning.AlgNone });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Hs256_token_keyed_with_the_realm_public_key_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            Signing = TestTokenSigning.Hs256WithPublicKey,
        });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_with_a_tampered_payload_is_unauthorized()
    {
        var userToken = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.User).Split('.');
        var adminToken = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.PrintYAdmin).Split('.');
        var tampered = string.Join('.', userToken[0], adminToken[1], userToken[2]);

        using var response = await _host.GetAsync("/me", tampered);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience) { Lifetime = TimeSpan.FromMinutes(5) });
        _host.Clock.Advance(TimeSpan.FromMinutes(5) + KeycloakAuthenticationOptions.ClockSkew + TimeSpan.FromSeconds(1));

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_expired_by_less_than_the_clock_skew_is_accepted()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience) { Lifetime = TimeSpan.FromMinutes(5) });
        _host.Clock.Advance(TimeSpan.FromMinutes(5) + KeycloakAuthenticationOptions.ClockSkew - TimeSpan.FromSeconds(1));

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Token_not_yet_valid_beyond_the_clock_skew_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            IssuedAtOffset = KeycloakAuthenticationOptions.ClockSkew + TimeSpan.FromSeconds(1),
        });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_without_an_expiry_is_unauthorized()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience) { Lifetime = null });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_valid_from_after_its_expiry_is_unauthorized()
    {
        // iat = now - 10 min, exp = now - 20 s (inside the skew), nbf = now - 10 s: only nbf > exp is wrong.
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            IssuedAtOffset = TimeSpan.FromMinutes(-10),
            Lifetime = TimeSpan.FromSeconds(580),
            NotBeforeOffset = TimeSpan.FromSeconds(590),
        });

        using var response = await _host.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.PrintXAdmin, "/printx-admin")]
    [InlineData(RealmRoles.PrintYAdmin, "/printy-admin")]
    public async Task Product_admin_passes_its_admin_only_endpoint(string adminRole, string path)
    {
        var token = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.User, adminRole);

        using var response = await _host.GetAsync(path, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // #133: the admin role is split per product, so one product's admin is not the other's.
    [Theory]
    [InlineData(RealmRoles.PrintXAdmin, "/printy-admin")]
    [InlineData(RealmRoles.PrintYAdmin, "/printx-admin")]
    public async Task Admin_of_one_product_is_forbidden_on_the_other_products_admin_only_endpoint(string adminRole, string path)
    {
        var token = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.User, adminRole);

        using var response = await _host.GetAsync(path, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Former_single_admin_role_is_forbidden_on_an_admin_only_endpoint()
    {
        var token = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.User, "admin");

        using var response = await _host.GetAsync("/printy-admin", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/printx-admin")]
    [InlineData("/printy-admin")]
    public async Task User_without_an_admin_role_is_forbidden_on_an_admin_only_endpoint(string path)
    {
        var token = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.User);

        using var response = await _host.GetAsync(path, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Role_claim_outside_realm_access_does_not_grant_the_role()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            Roles = [RealmRoles.User],
            Claims = new Dictionary<string, object>
            {
                ["role"] = RealmRoles.PrintYAdmin,
                ["roles"] = new[] { RealmRoles.PrintYAdmin },
                [System.Security.Claims.ClaimTypes.Role] = RealmRoles.PrintYAdmin,
            },
        });

        using var response = await _host.GetAsync("/printy-admin", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Current_user_sees_realm_roles()
    {
        var token = _host.Issuer.CreateUserToken(AuthTestHost.Audience, Subject, RealmRoles.PrintYAdmin);

        using var response = await _host.GetAsync("/is-printy-admin", token);

        Assert.Equal("true", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Endpoint_without_declared_authorization_is_closed_by_the_fallback_policy()
    {
        using var response = await _host.GetAsync("/undeclared");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_endpoint_is_open_without_a_token()
    {
        using var response = await _host.GetAsync("/anonymous");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task User_is_identified_in_log_scopes_by_subject_only()
    {
        var token = _host.Issuer.CreateToken(new TestTokenRequest(AuthTestHost.Audience)
        {
            Subject = Subject,
            Claims = new Dictionary<string, object>
            {
                ["email"] = "jane.doe@example.com",
                ["preferred_username"] = "jane.doe",
                ["name"] = "Jane Doe",
            },
        });

        using var response = await _host.GetAsync("/log", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(_host.Logs.Scopes, scope => scope.Contains($"CallerSubject={Subject}", StringComparison.Ordinal));
        Assert.DoesNotContain("jane.doe", _host.Logs.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Jane Doe", _host.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(token, _host.Logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Service_account_is_identified_in_log_scopes_by_client_and_its_address_is_never_logged()
    {
        const string ClientAddress = "203.0.113.77";
        var token = _host.Issuer.CreateServiceAccountToken(AuthTestHost.Audience, "printy-agent", ClientAddress);

        using var response = await _host.GetAsync("/log", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(_host.Logs.Scopes, scope => scope.Contains("CallerClient=printy-agent", StringComparison.Ordinal));
        Assert.DoesNotContain(ClientAddress, _host.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(token, _host.Logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rejected_token_with_personal_claims_does_not_leak_them_into_logs()
    {
        const string ClientAddress = "198.51.100.23";
        var token = _host.Issuer.CreateToken(new TestTokenRequest(KeycloakAudiences.PrintYApi)
        {
            Claims = new Dictionary<string, object>
            {
                ["email"] = "jane.doe@example.com",
                ["clientAddress"] = ClientAddress,
                ["clientHost"] = ClientAddress,
            },
        });

        using var response = await _host.GetAsync("/log", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotEmpty(_host.Logs.Messages);
        Assert.DoesNotContain(ClientAddress, _host.Logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("jane.doe", _host.Logs.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(token, _host.Logs.AllText, StringComparison.Ordinal);
    }
}
