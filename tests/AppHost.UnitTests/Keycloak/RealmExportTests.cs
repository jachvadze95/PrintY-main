using System.Text.Json;
using System.Text.RegularExpressions;

namespace AppHost.UnitTests.Keycloak;

/// <summary>
/// Guards the `printverse` realm export in deploy/keycloak (ADR 0004, #71): the clients, roles and
/// redirect URIs the products rely on, and that no user, password or secret value is committed.
/// The file is parsed only; no Keycloak container or Docker is needed.
/// </summary>
public sealed partial class RealmExportTests
{
    private static readonly string _exportPath =
        Path.Combine(AppContext.BaseDirectory, "Keycloak", "printverse-realm.json");

    private static readonly string[] _localOriginPrefixes = ["http://localhost:", "https://localhost:"];

    [Fact]
    public void Realm_is_named_printverse_and_enabled()
    {
        using var realm = LoadRealm();

        Assert.Equal("printverse", realm.RootElement.GetProperty("realm").GetString());
        Assert.True(realm.RootElement.GetProperty("enabled").GetBoolean());
    }

    [Theory]
    [InlineData("user")]
    [InlineData("creator")]
    [InlineData("admin")]
    [InlineData("operator")]
    public void Realm_role_exists(string role)
    {
        using var realm = LoadRealm();

        Assert.Contains(role, RealmRoleNames(realm));
    }

    [Fact]
    public void New_accounts_get_the_user_role_by_default()
    {
        using var realm = LoadRealm();

        var defaultRoleName = realm.RootElement.GetProperty("defaultRole").GetProperty("name").GetString();
        var defaultRole = RealmRoles(realm).Single(r => r.GetProperty("name").GetString() == defaultRoleName);
        var composites = defaultRole.GetProperty("composites").GetProperty("realm")
            .EnumerateArray().Select(r => r.GetString());

        Assert.Contains("user", composites);
    }

    [Theory]
    [InlineData("printx-web", "printx-api", "http://localhost:5173/*")]
    [InlineData("printy-admin", "printy-api", "http://localhost:5174/*")]
    public void Spa_client_is_public_with_authorization_code_and_pkce_only(string clientId, string audience, string redirectUri)
    {
        using var realm = LoadRealm();
        var client = Client(realm, clientId);

        Assert.True(client.GetProperty("publicClient").GetBoolean());
        Assert.True(client.GetProperty("standardFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.Equal("S256", client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString());
        Assert.Equal([redirectUri], StringArray(client, "redirectUris"));
        Assert.Equal([audience], Audiences(client));
    }

    [Theory]
    [InlineData("printx-web", new[] { "admin", "creator", "user" })]
    [InlineData("printy-admin", new[] { "admin", "operator" })]
    public void Spa_client_tokens_carry_only_its_product_roles(string clientId, string[] roles)
    {
        using var realm = LoadRealm();

        Assert.False(Client(realm, clientId).GetProperty("fullScopeAllowed").GetBoolean());
        Assert.Equal(roles, ScopedRoles(realm, clientId).Order());
    }

    [Fact]
    public void Agent_client_is_confidential_with_client_credentials_only()
    {
        using var realm = LoadRealm();
        var client = Client(realm, "printy-agent");

        Assert.False(client.GetProperty("publicClient").GetBoolean());
        Assert.True(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.False(client.GetProperty("standardFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("fullScopeAllowed").GetBoolean());
        Assert.Empty(ScopedRoles(realm, "printy-agent"));
        Assert.Empty(StringArray(client, "redirectUris"));
        Assert.Equal(["printy-api"], Audiences(client));
    }

    [Fact]
    public void Agent_client_secret_is_a_runtime_placeholder()
    {
        using var realm = LoadRealm();

        var secret = Client(realm, "printy-agent").GetProperty("secret").GetString();

        Assert.Equal("${PRINTY_AGENT_CLIENT_SECRET}", secret);
    }

    [Theory]
    [InlineData("printx-api")]
    [InlineData("printy-api")]
    public void Api_audience_client_is_bearer_only(string clientId)
    {
        using var realm = LoadRealm();
        var client = Client(realm, clientId);

        Assert.True(client.GetProperty("bearerOnly").GetBoolean());
        Assert.False(client.GetProperty("standardFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.False(client.TryGetProperty("secret", out _));
    }

    [Fact]
    public void Every_redirect_uri_and_web_origin_is_local()
    {
        using var realm = LoadRealm();

        var uris = Clients(realm)
            .SelectMany(c => StringArray(c, "redirectUris")
                .Concat(StringArray(c, "webOrigins"))
                .Concat(PostLogoutRedirectUris(c)))
            .ToList();

        Assert.NotEmpty(uris);
        Assert.All(uris, uri => Assert.Contains(_localOriginPrefixes, prefix => uri.StartsWith(prefix, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("users")]
    [InlineData("credentials")]
    [InlineData("federatedIdentities")]
    [InlineData("identityProviders")]
    [InlineData("components")]
    [InlineData("smtpServer")]
    public void Export_contains_no_users_credentials_or_keys(string propertyName)
    {
        using var realm = LoadRealm();

        Assert.DoesNotContain(propertyName, AllProperties(realm.RootElement).Select(p => p.Name));
    }

    [Fact]
    public void Every_secret_like_value_is_an_environment_placeholder()
    {
        using var realm = LoadRealm();

        var secretValues = AllProperties(realm.RootElement)
            .Where(p => SecretLikeName().IsMatch(p.Name))
            .Where(p => p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Array or JsonValueKind.Object)
            .ToList();

        Assert.NotEmpty(secretValues);
        Assert.All(secretValues, p => Assert.Matches(EnvironmentPlaceholder(), p.Value.ToString()));
    }

    private static JsonDocument LoadRealm() => JsonDocument.Parse(File.ReadAllText(_exportPath));

    private static JsonElement.ArrayEnumerator RealmRoles(JsonDocument realm) =>
        realm.RootElement.GetProperty("roles").GetProperty("realm").EnumerateArray();

    private static List<string?> RealmRoleNames(JsonDocument realm) =>
        RealmRoles(realm).Select(r => r.GetProperty("name").GetString()).ToList();

    private static JsonElement.ArrayEnumerator Clients(JsonDocument realm) =>
        realm.RootElement.GetProperty("clients").EnumerateArray();

    private static JsonElement Client(JsonDocument realm, string clientId) =>
        Clients(realm).Single(c => c.GetProperty("clientId").GetString() == clientId);

    private static List<string> StringArray(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var array)
            ? array.EnumerateArray().Select(v => v.GetString()!).ToList()
            : [];

    private static string[] PostLogoutRedirectUris(JsonElement client) =>
        client.TryGetProperty("attributes", out var attributes)
        && attributes.TryGetProperty("post.logout.redirect.uris", out var value)
            ? value.GetString()!.Split("##", StringSplitOptions.RemoveEmptyEntries)
            : [];

    private static List<string> ScopedRoles(JsonDocument realm, string clientId) =>
        realm.RootElement.GetProperty("scopeMappings").EnumerateArray()
            .Where(m => m.GetProperty("client").GetString() == clientId)
            .SelectMany(m => StringArray(m, "roles"))
            .ToList();

    private static List<string?> Audiences(JsonElement client) =>
        client.GetProperty("protocolMappers").EnumerateArray()
            .Where(m => m.GetProperty("protocolMapper").GetString() == "oidc-audience-mapper")
            .Select(m => m.GetProperty("config").GetProperty("included.client.audience").GetString())
            .ToList();

    private static IEnumerable<JsonProperty> AllProperties(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .SelectMany(p => AllProperties(p.Value).Prepend(p)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(AllProperties),
            _ => [],
        };

    // Property names that would carry a secret, password, key or token value in a Keycloak export.
    [GeneratedRegex("(?i)(secret|password|credential|privatekey|certificate|token)$")]
    private static partial Regex SecretLikeName();

    [GeneratedRegex(@"^\$\{[A-Z][A-Z0-9_]*\}$")]
    private static partial Regex EnvironmentPlaceholder();
}
