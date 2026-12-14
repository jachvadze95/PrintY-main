using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Testing.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PrintX.Api;
using Testcontainers.Keycloak;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;

[assembly: AssemblyFixture(typeof(Keycloak.IntegrationTests.KeycloakApiFixture))]

namespace Keycloak.IntegrationTests;

/// <summary>
/// A real Keycloak (the AppHost's image, Aspire's default tag) with the committed realm export, and the real PrintX.Api host
/// pointed at its realm. Every secret and password is generated per run. One per test assembly: Keycloak takes about 30 s to start.
/// </summary>
public sealed partial class KeycloakApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Realm = "printverse";
    public const string WebClient = "printx-web";
    public const string AgentClient = "printy-agent";
    public const string WebRedirectUri = "http://localhost:5173/auth/callback";

    // Same tag as the Keycloak resource of the AppHost: Aspire.Hosting.Keycloak 17.0.1 defaults to quay.io/keycloak/keycloak:26.8.
    private const string KeycloakImage = "quay.io/keycloak/keycloak:26.8";

    private readonly string _adminPassword = Secret();
    private readonly string _webSecret = Secret();
    private readonly string _agentSecret = Secret();
    private readonly KeycloakContainer _keycloak;
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
    private readonly HttpClient _http = new();

    public KeycloakApiFixture() =>
        _keycloak = new KeycloakBuilder(KeycloakImage)
            .WithUsername("admin")
            .WithPassword(_adminPassword)
            .WithRealm(Path.Combine(AppContext.BaseDirectory, "Keycloak", "printverse-realm.json"))
            .WithEnvironment("PRINTX_WEB_CLIENT_SECRET", _webSecret)
            .WithEnvironment("PRINTY_AGENT_CLIENT_SECRET", _agentSecret)
            .Build();

    /// <summary>The realm URL, which is the issuer of every token the tests fetch and the authority of the API host.</summary>
    public string Authority => $"{_keycloak.GetBaseAddress().TrimEnd('/')}/realms/{Realm}";

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_keycloak.StartAsync(), _postgres.StartAsync(), _rabbitMq.StartAsync());

        // Starts the host, so a startup failure fails every test with its cause.
        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _http.Dispose();
        await _keycloak.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }

    /// <summary>A GET on the API host with an optional bearer token.</summary>
    public async Task<HttpResponseMessage> GetApiAsync(string path, string? token)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new("Bearer", token);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>A user created through the admin API (never in the realm export) with a generated password.</summary>
    public async Task<TestUser> CreateUserAsync()
    {
        // The realm uses the email as the username (registrationEmailAsUsername).
        var name = $"user-{Guid.NewGuid():N}@example.test";
        var password = $"{Secret()}-aA1!";
        var admin = await AdminTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_keycloak.GetBaseAddress().TrimEnd('/')}/admin/realms/{Realm}/users")
        {
            Content = JsonContent.Create(new
            {
                username = name,
                email = name,
                emailVerified = true,
                firstName = "Test",
                lastName = "User",
                enabled = true,
                credentials = new[] { new { type = "password", value = password, temporary = false } },
            }),
        };
        request.Headers.Authorization = new("Bearer", admin);
        using var response = await _http.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"Creating the user: {(int)response.StatusCode} {body}");
        return new TestUser(name, password);
    }

    /// <summary>
    /// The authorization code flow with PKCE (S256) of <c>printx-web</c> over HTTP, without a browser: fetch the login page, post the
    /// credentials, read the code from the redirect (which is not followed) and exchange it with the client secret and the verifier.
    /// </summary>
    public async Task<JsonObject> SignInAsync(TestUser user, string scope)
    {
        var (error, token) = await TrySignInAsync(user, scope);
        Assert.True(token is not null, $"Keycloak refused the sign-in with scope '{scope}': {error}");
        return token;
    }

    /// <summary>
    /// <see cref="SignInAsync"/>, but when Keycloak refuses the first request (an <c>error</c> on the redirect URI, as for a scope the
    /// client may not have) the error comes back instead of failing.
    /// </summary>
    public async Task<(string? Error, JsonObject? Token)> TrySignInAsync(TestUser user, string scope)
    {
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
        var state = Base64Url(RandomNumberGenerator.GetBytes(16));

        using var browser = NewBrowser();
        using var loginPage = await browser.GetAsync(AuthorizeUrl(scope, state, verifier), TestContext.Current.CancellationToken);
        if (loginPage.StatusCode == HttpStatusCode.Found)
        {
            var refused = System.Web.HttpUtility.ParseQueryString(loginPage.Headers.Location!.Query)["error"];
            Assert.False(string.IsNullOrEmpty(refused), $"Unexpected redirect {loginPage.Headers.Location}");
            return (refused, null);
        }

        var html = await loginPage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(loginPage.StatusCode == HttpStatusCode.OK, $"Login page: {(int)loginPage.StatusCode} {Location(loginPage)} {html}");

        var action = LoginFormAction().Match(html);
        Assert.True(action.Success, $"No login form in the page: {html}");

        // The cookies are carried by hand: Keycloak marks them Secure, which a cookie container would not send over http.
        using var post = new HttpRequestMessage(HttpMethod.Post, WebUtility.HtmlDecode(action.Groups["action"].Value))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["username"] = user.Name,
                ["password"] = user.Password,
                ["credentialId"] = string.Empty,
            }),
        };
        post.Headers.Add("Cookie", string.Join("; ", loginPage.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        using var submit = await browser.SendAsync(post, TestContext.Current.CancellationToken);
        var submitBody = await submit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(submit.StatusCode == HttpStatusCode.Found, $"Login post: {(int)submit.StatusCode} {submitBody}");

        var redirect = submit.Headers.Location!;
        Assert.StartsWith(WebRedirectUri, redirect.ToString(), StringComparison.Ordinal);
        var query = System.Web.HttpUtility.ParseQueryString(redirect.Query);
        Assert.Equal(state, query["state"]);
        var code = query["code"];
        Assert.False(string.IsNullOrEmpty(code), $"No code in the redirect {redirect}");

        var token = await TokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = WebClient,
            ["client_secret"] = _webSecret,
            ["code"] = code,
            ["redirect_uri"] = WebRedirectUri,
            ["code_verifier"] = verifier,
        });
        return (null, token);
    }

    private static HttpClient NewBrowser() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

    private string AuthorizeUrl(string scope, string state, string verifier) =>
        $"{Authority}/protocol/openid-connect/auth"
        + $"?client_id={WebClient}&response_type=code&scope={Uri.EscapeDataString(scope)}"
        + $"&redirect_uri={Uri.EscapeDataString(WebRedirectUri)}&state={state}"
        + $"&code_challenge={Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))}&code_challenge_method=S256";

    /// <summary>The <c>printy-agent</c> client credentials grant.</summary>
    public Task<JsonObject> AgentTokenAsync() => TokenAsync(new Dictionary<string, string>
    {
        ["grant_type"] = "client_credentials",
        ["client_id"] = AgentClient,
        ["client_secret"] = _agentSecret,
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development, because the host accepts an http realm URL (the container) only there. Settings, not app configuration
        // callbacks: Program reads the connection string before Build(). No test token issuer: the host validates against Keycloak.
        builder.UseEnvironment(Environments.Development);
        builder.UseSetting($"ConnectionStrings:{PrintXModules.ConnectionName}", _postgres.GetConnectionString());
        builder.UseSetting($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", _rabbitMq.GetConnectionString());
        builder.UseSetting("Keycloak:Authority", Authority);
        builder.UseInMemoryFileStorage(new InMemoryFileStorage());
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services => services.RunWolverineInSoloMode());
    }

    private static string Location(HttpResponseMessage response) => response.Headers.Location?.ToString() ?? string.Empty;

    private async Task<JsonObject> TokenAsync(Dictionary<string, string> form)
    {
        using var response = await _http.PostAsync(
            $"{Authority}/protocol/openid-connect/token",
            new FormUrlEncodedContent(form),
            TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"Token endpoint ({form["grant_type"]}): {(int)response.StatusCode} {body}");
        return JsonNode.Parse(body)!.AsObject();
    }

    private async Task<string> AdminTokenAsync()
    {
        using var response = await _http.PostAsync(
            $"{_keycloak.GetBaseAddress().TrimEnd('/')}/realms/master/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = "admin-cli",
                ["username"] = "admin",
                ["password"] = _adminPassword,
            }),
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken))!["access_token"]!.GetValue<string>();
    }

    private static string Secret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [GeneratedRegex("""<form[^>]*id="kc-form-login"[^>]*action="(?<action>[^"]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex LoginFormAction();
}

/// <summary>A realm user: the email is the user name.</summary>
public sealed record TestUser(string Name, string Password);
