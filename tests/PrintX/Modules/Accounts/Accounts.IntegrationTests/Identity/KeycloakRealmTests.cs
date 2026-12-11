using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Accounts.Application.Identity;
using Accounts.Domain;
using Accounts.Infrastructure.Identity;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Testcontainers.Keycloak;

namespace Accounts.IntegrationTests.Identity;

/// <summary>
/// The real Keycloak with the committed realm export (secrets are test values): the printx-accounts service account can
/// give a user the creator role with the adapter, and the next refresh grant of the BFF client carries it (ADR 0019,
/// decision 5), which is what <c>sessionRefreshRequired</c> relies on. One container for the class: about 30 s to start.
/// </summary>
public sealed class KeycloakRealmTests(KeycloakRealmTests.RealmFixture keycloak) : IClassFixture<KeycloakRealmTests.RealmFixture>
{
    [Fact]
    public async Task The_service_account_gives_the_creator_role_and_the_next_refresh_carries_it()
    {
        var user = await keycloak.CreateUserAsync();
        var signedIn = await keycloak.SignInAsync(user);
        Assert.DoesNotContain(RealmRoles.Creator, RolesOf(signedIn.AccessToken));
        Assert.Contains(RealmRoles.User, RolesOf(signedIn.AccessToken));

        var result = await keycloak.AssignAsync(user.Id);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        var refreshed = await keycloak.RefreshAsync(signedIn.RefreshToken);
        Assert.Contains(RealmRoles.Creator, RolesOf(refreshed));
        Assert.Contains(RealmRoles.User, RolesOf(refreshed));
    }

    [Fact]
    public async Task Assigning_the_role_twice_succeeds()
    {
        var user = await keycloak.CreateUserAsync();

        var first = await keycloak.AssignAsync(user.Id);
        var second = await keycloak.AssignAsync(user.Id);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
    }

    [Fact]
    public async Task A_user_that_does_not_exist_is_refused_like_any_user_the_account_may_not_read()
    {
        // Without a view permission Keycloak does not say whether a user exists: it answers 403 for an unknown id, as for a user
        // the service account has no view on. The adapter cannot tell that from a missing bootstrap, so it does not guess a
        // 404: a user deleted after sign-in (rare, the token lives 5 minutes) ends as a generic 500.
        await Assert.ThrowsAsync<InvalidOperationException>(() => keycloak.AssignAsync(Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task A_wrong_client_secret_is_a_misconfiguration()
    {
        var user = await keycloak.CreateUserAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => keycloak.RoleAdmin(secret: "not-the-secret").AssignRealmRoleAsync(user.Id, RealmRoles.Creator, TestContext.Current.CancellationToken));
    }

    // ADR 0025 option 7A: the same token that may map creator may do nothing else. Each call targets a real user.
    [Fact]
    public async Task The_service_account_cannot_map_any_other_role()
    {
        var user = await keycloak.CreateUserAsync();
        var admin = await keycloak.RoleIdAsync(RealmRoles.PrintXAdmin);

        var status = await keycloak.ServiceAccountCallAsync(
            HttpMethod.Post, $"users/{user.Id}/role-mappings/realm", new[] { new { id = admin, name = RealmRoles.PrintXAdmin } });

        Assert.Equal(HttpStatusCode.Forbidden, status);
    }

    // The adapter posts to the user id it has and never searches, so the permissions grant no view: a leaked secret reads no profile.
    [Fact]
    public async Task The_service_account_cannot_read_a_user()
    {
        var user = await keycloak.CreateUserAsync();

        Assert.Equal(HttpStatusCode.Forbidden, await keycloak.ServiceAccountCallAsync(HttpMethod.Get, $"users/{user.Id}"));
        Assert.Equal(HttpStatusCode.Forbidden, await keycloak.ServiceAccountCallAsync(HttpMethod.Get, $"users/{user.Id}/role-mappings/realm"));
    }

    [Fact]
    public async Task The_service_account_cannot_reset_a_password()
    {
        var user = await keycloak.CreateUserAsync();

        var status = await keycloak.ServiceAccountCallAsync(
            HttpMethod.Put, $"users/{user.Id}/reset-password", new { type = "password", value = "Taken-Over-1234!", temporary = false });

        Assert.Equal(HttpStatusCode.Forbidden, status);
    }

    [Fact]
    public async Task The_service_account_cannot_delete_a_user()
    {
        var user = await keycloak.CreateUserAsync();

        var status = await keycloak.ServiceAccountCallAsync(HttpMethod.Delete, $"users/{user.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, status);
        // The user is still there and can sign in.
        Assert.NotNull((await keycloak.SignInAsync(user)).AccessToken);
    }

    private static List<string> RolesOf(string accessToken)
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        var realmAccess = JsonNode.Parse(token.Claims.Single(c => c.Type == "realm_access").Value)!;
        return realmAccess["roles"]!.AsArray().Select(r => r!.GetValue<string>()).ToList();
    }

    public sealed record TestUser(string Id, string Name, string Password);

    public sealed record SignedIn(string AccessToken, string RefreshToken);

    public sealed class RealmFixture : IAsyncLifetime
    {
        // Test values only: the container is thrown away. The realm export holds placeholders for all three secrets.
        private const string AdminPassword = "admin-test-password";
        private const string WebSecret = "test-printx-web-secret-0123456789";
        private const string AccountsSecret = "test-printx-accounts-secret-0123456789";
        private const string Realm = "printverse";

        private readonly KeycloakContainer _container = new KeycloakBuilder("quay.io/keycloak/keycloak:26.8")
            .WithUsername("admin")
            .WithPassword(AdminPassword)
            .WithRealm(Path.Combine(AppContext.BaseDirectory, "Keycloak", "printverse-realm.json"))
            .WithEnvironment("PRINTX_WEB_CLIENT_SECRET", WebSecret)
            .WithEnvironment("PRINTX_ACCOUNTS_CLIENT_SECRET", AccountsSecret)
            .WithEnvironment("PRINTY_AGENT_CLIENT_SECRET", "test-printy-agent-secret-0123456789")
            .Build();

        private readonly HttpClient _http = new();

        private Uri BaseAddress => new(_container.GetBaseAddress());

        public async ValueTask InitializeAsync()
        {
            await _container.StartAsync();
            _http.BaseAddress = BaseAddress;

            // The BFF client signs in with the authorization code flow only; a test has no browser, so the password grant
            // is switched on for the test realm only. Roles in the token are the same either way.
            var admin = await AdminTokenAsync();
            using var found = await SendAsync(HttpMethod.Get, Url("clients?clientId=printx-web"), admin, content: null);
            found.EnsureSuccessStatusCode();
            var client = (await found.Content.ReadFromJsonAsync<JsonArray>())![0]!.AsObject();
            client["directAccessGrantsEnabled"] = true;
            using var update = await SendAsync(HttpMethod.Put, Url($"clients/{client["id"]!.GetValue<string>()}"), admin, JsonContent.Create(client));
            update.EnsureSuccessStatusCode();

            await RunBootstrapAsync();
        }

        // The script the AppHost and the deploy run after the realm import: fine-grained permissions of printx-accounts (ADR 0025).
        // Run twice: it must be idempotent.
        private async Task RunBootstrapAsync()
        {
            for (var run = 1; run <= 2; run++)
            {
                var info = new System.Diagnostics.ProcessStartInfo("sh") { RedirectStandardOutput = true, RedirectStandardError = true };
                info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Keycloak", "bootstrap-accounts-permissions.sh"));
                info.Environment["KEYCLOAK_URL"] = _container.GetBaseAddress().TrimEnd('/');
                info.Environment["KEYCLOAK_ADMIN"] = "admin";
                info.Environment["KEYCLOAK_ADMIN_PASSWORD"] = AdminPassword;
                using var process = System.Diagnostics.Process.Start(info)!;
                var output = await Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
                await process.WaitForExitAsync();
                Assert.True(process.ExitCode == 0, $"bootstrap run {run} exited {process.ExitCode}: {output[0]} {output[1]}");
            }
        }

        /// <summary>The status of a call to the admin API made with the service account's own token, as PrintX.Api would.</summary>
        public async Task<HttpStatusCode> ServiceAccountCallAsync(HttpMethod method, string path, object? body = null)
        {
            var token = await ServiceAccountTokenAsync();
            using var response = await SendAsync(method, Url(path), token, body is null ? null : JsonContent.Create(body));
            return response.StatusCode;
        }

        public async Task<string> RoleIdAsync(string name)
        {
            using var response = await SendAsync(HttpMethod.Get, Url($"roles/{name}"), await AdminTokenAsync(), content: null);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();
        }

        private async Task<string> ServiceAccountTokenAsync()
        {
            var token = await TokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "printx-accounts",
                ["client_secret"] = AccountsSecret,
            });
            return token["access_token"]!.GetValue<string>();
        }

        public async ValueTask DisposeAsync()
        {
            _http.Dispose();
            await _container.DisposeAsync();
        }

        public KeycloakRoleAdmin RoleAdmin(string secret = AccountsSecret)
        {
            var options = Options.Create(new KeycloakAdminOptions { ClientSecret = secret, BaseUrl = _container.GetBaseAddress() });
            var http = new HttpClient { BaseAddress = BaseAddress };
            return new KeycloakRoleAdmin(http, new KeycloakAdminTokens(options, TimeProvider.System), options, NullLogger<KeycloakRoleAdmin>.Instance);
        }

        /// <summary>Assigns the role with the adapter; when Keycloak refuses, the exception also says what the service account's token carries.</summary>
        public async Task<Result> AssignAsync(string userId)
        {
            try
            {
                return await RoleAdmin().AssignRealmRoleAsync(userId, RealmRoles.Creator, TestContext.Current.CancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException($"{ex.Message} Service account token: {await ServiceAccountClaimsAsync()}", ex);
            }
        }

        public async Task<TestUser> CreateUserAsync()
        {
            // The realm uses the email as the username (registrationEmailAsUsername): that is the name to sign in with.
            var name = $"user-{Guid.NewGuid():N}@example.test";
            var password = $"Pw-{Guid.NewGuid():N}-aA1!";
            var admin = await AdminTokenAsync();
            using var response = await SendAsync(HttpMethod.Post, Url("users"), admin, JsonContent.Create(new
            {
                username = name,
                email = name,
                emailVerified = true,
                firstName = "Test",
                lastName = "User",
                enabled = true,
                credentials = new[] { new { type = "password", value = password, temporary = false } },
            }));
            response.EnsureSuccessStatusCode();
            var id = response.Headers.Location!.Segments[^1];
            return new TestUser(id, name, password);
        }

        public async Task<SignedIn> SignInAsync(TestUser user)
        {
            var token = await TokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = "printx-web",
                ["client_secret"] = WebSecret,
                ["username"] = user.Name,
                ["password"] = user.Password,
            });
            return new SignedIn(token["access_token"]!.GetValue<string>(), token["refresh_token"]!.GetValue<string>());
        }

        public async Task<string> RefreshAsync(string refreshToken)
        {
            var token = await TokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = "printx-web",
                ["client_secret"] = WebSecret,
                ["refresh_token"] = refreshToken,
            });
            return token["access_token"]!.GetValue<string>();
        }

        private async Task<string> ServiceAccountClaimsAsync()
        {
            using var response = await _http.PostAsync(
                $"realms/{Realm}/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = "printx-accounts",
                    ["client_secret"] = AccountsSecret,
                }));
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                return $"{(int)response.StatusCode} {body}";
            }

            var accessToken = JsonNode.Parse(body)!["access_token"]!.GetValue<string>();
            var token = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
            var claims = string.Join("; ", token.Claims.Where(c => c.Type is "iss" or "aud" or "azp" or "sub" or "resource_access" or "realm_access" or "scope" or "typ").Select(c => $"{c.Type}={c.Value}"));

            // What the admin API itself says to this token.
            using var probe = await SendAsync(HttpMethod.Get, Url("users?max=1"), accessToken, content: null);
            var probeBody = await probe.Content.ReadAsStringAsync();
            return $"{claims}. GET users: {(int)probe.StatusCode} {probeBody[..Math.Min(300, probeBody.Length)]}";
        }

        private async Task<string> AdminTokenAsync()
        {
            using var response = await _http.PostAsync(
                "realms/master/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "password",
                    ["client_id"] = "admin-cli",
                    ["username"] = "admin",
                    ["password"] = AdminPassword,
                }));
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonObject>())!["access_token"]!.GetValue<string>();
        }

        private async Task<JsonObject> TokenAsync(Dictionary<string, string> form)
        {
            using var response = await _http.PostAsync($"realms/{Realm}/protocol/openid-connect/token", new FormUrlEncodedContent(form));
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
            return JsonNode.Parse(body)!.AsObject();
        }

        private static string Url(string path) => $"admin/realms/{Realm}/{path}";

        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string adminToken, HttpContent? content)
        {
            using var request = new HttpRequestMessage(method, url) { Content = content };
            request.Headers.Authorization = new("Bearer", adminToken);
            return await _http.SendAsync(request);
        }
    }
}
