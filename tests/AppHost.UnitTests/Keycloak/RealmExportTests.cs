using System.Text.Json;
using System.Text.Json.Nodes;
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

    [Fact]
    public void Realm_is_named_printverse_and_enabled()
    {
        using var realm = LoadRealm();

        Assert.Equal("printverse", realm.RootElement.GetProperty("realm").GetString());
        Assert.True(realm.RootElement.GetProperty("enabled").GetBoolean());
    }

    // Keycloak's description columns hold 255 characters: a longer one fails the whole import and the container exits.
    [Fact]
    public void Every_description_fits_the_keycloak_column()
    {
        using var realm = LoadRealm();

        var descriptions = AllProperties(realm.RootElement).Where(p => p.Name == "description" && p.Value.ValueKind == JsonValueKind.String).ToList();

        Assert.NotEmpty(descriptions);
        Assert.All(descriptions, p => Assert.True(p.Value.GetString()!.Length <= 255, p.Value.GetString()));
    }

    [Theory]
    [InlineData("user")]
    [InlineData("creator")]
    [InlineData("printx-admin")]
    [InlineData("printy-admin")]
    [InlineData("operator")]
    public void Realm_role_exists(string role)
    {
        using var realm = LoadRealm();

        Assert.Contains(role, RealmRoleNames(realm));
    }

    // The owner split the single admin role on 2026-12-09 (#133): a PrintX admin is no longer a PrintY admin.
    [Fact]
    public void Single_admin_role_no_longer_exists()
    {
        using var realm = LoadRealm();

        Assert.DoesNotContain("admin", RealmRoleNames(realm));
    }

    [Theory]
    [InlineData("printx-admin", "Administrator of PrintX")]
    [InlineData("printy-admin", "Administrator of PrintY")]
    public void Admin_role_is_described_as_its_product_administrator(string role, string descriptionStart)
    {
        using var realm = LoadRealm();

        Assert.StartsWith(descriptionStart, RealmRoleDescription(realm, role), StringComparison.Ordinal);
    }

    // A realm role and a client may share a name in Keycloak; the description says which one this is.
    [Fact]
    public void Printy_admin_role_description_says_it_is_not_the_client()
    {
        using var realm = LoadRealm();

        Assert.Contains("not the client printy-admin", RealmRoleDescription(realm, "printy-admin"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("printx-web", "printx-admin", "printy-admin")]
    [InlineData("printy-admin", "printy-admin", "printx-admin")]
    public void Spa_client_carries_only_its_own_product_admin_role(string clientId, string ownAdminRole, string otherAdminRole)
    {
        using var realm = LoadRealm();
        var scopedRoles = ScopedRoles(realm, clientId);

        Assert.Contains(ownAdminRole, scopedRoles);
        Assert.DoesNotContain(otherAdminRole, scopedRoles);
        Assert.DoesNotContain("admin", scopedRoles);
    }

    [Fact]
    public void New_accounts_get_the_user_role_by_default()
    {
        using var realm = LoadRealm();

        Assert.Contains("user", DefaultRoleComposites(realm));
    }

    // Keycloak always adds offline_access to the default role on import, so offline tokens are blocked per client:
    // a client gets the realm's optional scopes (offline_access among them) unless it declares its own list.
    // Declaring the list also drops the realm's default scopes, so the client must name those itself.
    [Theory]
    [InlineData("printx-web")]
    [InlineData("printy-admin")]
    [InlineData("printy-agent")]
    public void Token_client_declares_its_scopes_without_offline_access(string clientId)
    {
        using var realm = LoadRealm();
        var client = Client(realm, clientId);

        Assert.True(client.TryGetProperty("optionalClientScopes", out _));
        Assert.DoesNotContain("offline_access", StringArray(client, "optionalClientScopes"));
        Assert.DoesNotContain("offline_access", StringArray(client, "defaultClientScopes"));
        Assert.Contains("basic", StringArray(client, "defaultClientScopes"));
        Assert.Contains("roles", StringArray(client, "defaultClientScopes"));
    }

    [Fact]
    public void No_client_allows_implicit_password_device_or_ciba_grants()
    {
        using var realm = LoadRealm();

        Assert.All(Clients(realm), client =>
        {
            Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
            Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
            Assert.Equal("false", client.GetProperty("attributes").GetProperty("oauth2.device.authorization.grant.enabled").GetString());
            Assert.Equal("false", client.GetProperty("attributes").GetProperty("oidc.ciba.grant.enabled").GetString());
        });
    }

    [Fact]
    public void Only_the_two_spas_use_the_authorization_code_flow()
    {
        using var realm = LoadRealm();

        Assert.Equal(["printx-web", "printy-admin"], ClientIdsWith(realm, "standardFlowEnabled"));
    }

    [Fact]
    public void Only_the_agent_and_the_accounts_client_have_a_service_account()
    {
        using var realm = LoadRealm();

        Assert.Equal(["printx-accounts", "printy-agent"], ClientIdsWith(realm, "serviceAccountsEnabled"));
    }

    // The only users in the export are the service-account users of those clients: no person, no password.
    [Fact]
    public void Export_users_are_service_accounts_only()
    {
        using var realm = LoadRealm();

        var users = realm.RootElement.GetProperty("users").EnumerateArray().ToList();

        var user = Assert.Single(users);
        Assert.Equal("printx-accounts", user.GetProperty("serviceAccountClientId").GetString());
        Assert.False(user.TryGetProperty("credentials", out _));
        Assert.False(user.TryGetProperty("clientRoles", out _));
    }

    // ADR 0025 option 7A: PrintX.Api gives a user the creator role through the admin API with this client. It holds no
    // realm-management role (no manage-users): its only power is the fine-grained permissions that
    // deploy/keycloak/bootstrap-accounts-permissions.sh creates for the delegate role (map the creator role, view and map
    // roles on users), so it cannot reset a password, delete a user or map any other role.
    [Fact]
    public void Accounts_client_is_a_confidential_service_account_with_no_realm_management_role()
    {
        using var realm = LoadRealm();
        var client = Client(realm, "printx-accounts");

        Assert.False(client.GetProperty("publicClient").GetBoolean());
        Assert.Equal("client-secret", client.GetProperty("clientAuthenticatorType").GetString());
        Assert.Equal("${PRINTX_ACCOUNTS_CLIENT_SECRET}", client.GetProperty("secret").GetString());
        Assert.True(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.False(client.GetProperty("standardFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("fullScopeAllowed").GetBoolean());
        Assert.Empty(StringArray(client, "redirectUris"));
        Assert.Empty(StringArray(client, "webOrigins"));
        // The token carries the delegate role (the role policy of the permissions reads it) and nothing else.
        Assert.Equal(["printx-accounts-delegate"], ScopedRoles(realm, "printx-accounts"));
        Assert.DoesNotContain("offline_access", StringArray(client, "defaultClientScopes"));
        // Keycloak 26.8.2 rejects admin API tokens that lack this scope (and the admin API audience it adds) with a 401.
        Assert.Contains("kc-admin-api", StringArray(client, "defaultClientScopes"));
        Assert.Empty(StringArray(client, "optionalClientScopes"));
        Assert.False(client.TryGetProperty("protocolMappers", out _));

        var user = realm.RootElement.GetProperty("users").EnumerateArray().Single();
        Assert.Equal(["printx-accounts-delegate"], StringArray(user, "realmRoles"));
        Assert.False(user.TryGetProperty("clientRoles", out _));
        Assert.False(realm.RootElement.TryGetProperty("clientScopeMappings", out _));
        Assert.DoesNotContain("manage-users", File.ReadAllText(_exportPath), StringComparison.Ordinal);
    }

    // The permissions reference these ids (the bootstrap script has them as constants).
    [Fact]
    public void Delegate_role_id_is_pinned_to_the_id_the_bootstrap_script_uses()
    {
        using var realm = LoadRealm();

        var delegateRole = RealmRoles(realm).Single(r => r.GetProperty("name").GetString() == "printx-accounts-delegate");

        Assert.Equal("7e2f4a9c-1d83-4b65-a0c7-3f9d6e5b8a12", delegateRole.GetProperty("id").GetString());
    }

    // The adapter posts this id with the role name (KeycloakAdminOptions.DefaultCreatorRoleId); Keycloak refuses a mismatch.
    [Fact]
    public void Creator_role_id_is_pinned_to_the_id_the_adapter_posts()
    {
        using var realm = LoadRealm();

        var creator = RealmRoles(realm).Single(r => r.GetProperty("name").GetString() == "creator");

        Assert.Equal("b6d3c1a2-5f47-4e8b-9a10-2c7e4d8f1a36", creator.GetProperty("id").GetString());
    }

    [Fact]
    public void Every_public_client_requires_pkce_s256()
    {
        using var realm = LoadRealm();

        var publicClients = Clients(realm).Where(c => c.GetProperty("publicClient").GetBoolean()).ToList();

        Assert.NotEmpty(publicClients);
        Assert.All(publicClients, client =>
            Assert.Equal("S256", client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString()));
    }

    [Fact]
    public void Printy_admin_is_a_public_client_with_authorization_code_and_pkce_only()
    {
        using var realm = LoadRealm();
        var client = Client(realm, "printy-admin");

        Assert.True(client.GetProperty("publicClient").GetBoolean());
        Assert.True(client.GetProperty("standardFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.Equal("S256", client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString());
        Assert.Equal(["http://localhost:5174/*"], StringArray(client, "redirectUris"));
        Assert.Equal(["printy-api"], Audiences(client));
    }

    // ADR 0019: the Nuxt server is the OIDC client, so printx-web is confidential and has exact URIs only.
    [Fact]
    public void Printx_web_is_a_confidential_client_with_authorization_code_and_pkce_only()
    {
        using var realm = LoadRealm();
        var client = Client(realm, "printx-web");

        Assert.False(client.GetProperty("publicClient").GetBoolean());
        Assert.Equal("client-secret", client.GetProperty("clientAuthenticatorType").GetString());
        Assert.True(client.GetProperty("standardFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.Equal("S256", client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString());
        Assert.Equal(["printx-api"], Audiences(client));
        Assert.DoesNotContain("SPA", client.GetProperty("description").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Public client", client.GetProperty("description").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Printx_web_secret_is_a_runtime_placeholder()
    {
        using var realm = LoadRealm();

        Assert.Equal("${PRINTX_WEB_CLIENT_SECRET}", Client(realm, "printx-web").GetProperty("secret").GetString());
    }

    [Fact]
    public void Printx_web_allows_exactly_the_callback_and_the_home_page_and_no_browser_origin()
    {
        using var realm = LoadRealm();
        var client = Client(realm, "printx-web");

        Assert.Equal(["http://localhost:5173/auth/callback"], StringArray(client, "redirectUris"));
        Assert.Equal(["http://localhost:5173/"], PostLogoutRedirectUris(client));
        Assert.Empty(StringArray(client, "webOrigins"));
        Assert.DoesNotContain("web-origins", StringArray(client, "defaultClientScopes"));
        Assert.False(client.GetProperty("frontchannelLogout").GetBoolean());
    }

    [Theory]
    [InlineData("printx-web", new[] { "creator", "printx-admin", "user" })]
    [InlineData("printy-admin", new[] { "operator", "printy-admin" })]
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
        Assert.False(client.GetProperty("implicitFlowEnabled").GetBoolean());
        Assert.False(client.GetProperty("directAccessGrantsEnabled").GetBoolean());
        Assert.False(client.GetProperty("serviceAccountsEnabled").GetBoolean());
        Assert.False(client.TryGetProperty("secret", out _));
    }

    [Fact]
    public void Every_client_uri_points_to_localhost()
    {
        using var realm = LoadRealm();

        Assert.NotEmpty(ClientUris(realm));
        Assert.Empty(NonLocalUris(realm));
    }

    // Proves the locality check above parses the host instead of matching a prefix, and rejects wildcards
    // other than one trailing `/*` on redirect and post-logout URIs.
    [Theory]
    [InlineData("printx-web", "webOrigins", "http://localhost:5173@evil.example")]
    [InlineData("printx-web", "redirectUris", "http://localhost:1@evil.example/*")]
    [InlineData("printx-web", "post.logout.redirect.uris", "http://localhost:5173/*##http://localhost:1@evil.example/*")]
    [InlineData("printx-web", "rootUrl", "https://evil.example")]
    [InlineData("printx-web", "baseUrl", "//evil.example/")]
    [InlineData("printy-admin", "redirectUris", "http://localhost.evil.example/*")]
    [InlineData("printy-admin", "redirectUris", "http://localhost*")]
    [InlineData("printy-admin", "redirectUris", "http://localhost:5173*")]
    [InlineData("printy-admin", "redirectUris", "http://localhost:5173/*/*")]
    [InlineData("printx-web", "post.logout.redirect.uris", "http://localhost:5173*")]
    [InlineData("printx-web", "webOrigins", "http://localhost:5173/*")]
    [InlineData("printx-web", "baseUrl", "/*")]
    [InlineData("printy-agent", "redirectUris", "https://evil.example/*")]
    [InlineData("printy-agent", "adminUrl", "https://evil.example")]
    [InlineData("printx-api", "rootUrl", "https://user@localhost:5173")]
    [InlineData("printy-api", "adminUrl", "file:///etc/passwd")]
    public void A_non_local_client_uri_fails_the_locality_check(string clientId, string property, string value)
    {
        using var realm = LoadRealmWith(clientId, property, value);

        Assert.NotEmpty(NonLocalUris(realm));
    }

    [Theory]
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

    // The export with one client URI added or replaced: arrays get the value appended, other properties are set.
    private static JsonDocument LoadRealmWith(string clientId, string property, string value)
    {
        var root = JsonNode.Parse(File.ReadAllText(_exportPath))!;
        var client = root["clients"]!.AsArray().Single(c => c!["clientId"]!.GetValue<string>() == clientId)!.AsObject();
        switch (property)
        {
            case "redirectUris" or "webOrigins":
                (client[property] ??= new JsonArray()).AsArray().Add(value);
                break;
            case "post.logout.redirect.uris":
                (client["attributes"] ??= new JsonObject())[property] = value;
                break;
            default:
                client[property] = value;
                break;
        }

        return JsonDocument.Parse(root.ToJsonString());
    }

    private static List<string?> DefaultRoleComposites(JsonDocument realm)
    {
        var defaultRoleName = realm.RootElement.GetProperty("defaultRole").GetProperty("name").GetString();
        var defaultRole = RealmRoles(realm).Single(r => r.GetProperty("name").GetString() == defaultRoleName);
        return defaultRole.GetProperty("composites").GetProperty("realm").EnumerateArray().Select(r => r.GetString()).ToList();
    }

    private static List<string?> ClientIdsWith(JsonDocument realm, string flag) =>
        Clients(realm)
            .Where(c => c.GetProperty(flag).GetBoolean())
            .Select(c => c.GetProperty("clientId").GetString())
            .Order(StringComparer.Ordinal)
            .ToList();

    // Every URI a client declares, with what Keycloak accepts there: a relative path (resolved against rootUrl
    // or the Keycloak server, so still local) and, on redirect and post-logout URIs only, one trailing `/*`.
    private static List<(string Value, bool RelativeAllowed, bool TrailingWildcardAllowed)> ClientUris(JsonDocument realm) =>
        Clients(realm)
            .SelectMany(c => StringArray(c, "redirectUris").Concat(PostLogoutRedirectUris(c)).Select(v => (v, true, true))
                .Concat(OptionalString(c, "baseUrl").Select(v => (v, true, false)))
                .Concat(StringArray(c, "webOrigins").Concat(OptionalString(c, "rootUrl")).Concat(OptionalString(c, "adminUrl"))
                    .Select(v => (v, false, false))))
            .ToList();

    private static List<string> NonLocalUris(JsonDocument realm) =>
        ClientUris(realm)
            .Where(u => !IsLocal(u.TrailingWildcardAllowed ? WithoutTrailingWildcard(u.Value) : u.Value, u.RelativeAllowed))
            .Select(u => u.Value)
            .ToList();

    // Keycloak treats `*` as "any suffix", so `http://localhost*` would also match `http://localhost.evil.example`.
    // Only one trailing `/*` is removed; any `*` left over fails the check.
    private static string WithoutTrailingWildcard(string value) =>
        value.EndsWith("/*", StringComparison.Ordinal) ? value[..^1] : value;

    private static bool IsLocal(string value, bool relativeAllowed) =>
        !value.Contains('*', StringComparison.Ordinal)
        && ((relativeAllowed && IsRelativePath(value)) || IsLocalAbsoluteUri(value));

    private static bool IsRelativePath(string value) =>
        value.StartsWith('/') && !value.StartsWith("//", StringComparison.Ordinal) && !value.Contains('\\', StringComparison.Ordinal);

    private static bool IsLocalAbsoluteUri(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.Host == "localhost"
        && uri.UserInfo.Length == 0;

    private static string[] OptionalString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) ? [value.GetString()!] : [];

    private static JsonElement.ArrayEnumerator RealmRoles(JsonDocument realm) =>
        realm.RootElement.GetProperty("roles").GetProperty("realm").EnumerateArray();

    private static List<string?> RealmRoleNames(JsonDocument realm) =>
        RealmRoles(realm).Select(r => r.GetProperty("name").GetString()).ToList();

    private static string RealmRoleDescription(JsonDocument realm, string role) =>
        RealmRoles(realm).Single(r => r.GetProperty("name").GetString() == role).GetProperty("description").GetString()!;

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
