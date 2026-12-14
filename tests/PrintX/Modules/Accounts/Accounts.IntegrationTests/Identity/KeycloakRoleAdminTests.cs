using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Accounts.Application.Identity;
using Accounts.Domain;
using Accounts.Infrastructure.Identity;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Testing.Time;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Accounts.IntegrationTests.Identity;

/// <summary>
/// The Keycloak admin adapter against a stubbed Keycloak (no network): the shape of both requests, the token cache and
/// its refetch, and what each answer becomes. The real Keycloak is covered by <see cref="KeycloakRealmTests"/>.
/// </summary>
public sealed class KeycloakRoleAdminTests : IDisposable
{
    private const string User = "9d1a0c3e-7b52-4f48-a3d6-5e8c1b2a4f70";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly StubKeycloak _keycloak = new();
    private KeycloakAdminTokens? _tokens;

    public void Dispose()
    {
        _tokens?.Dispose();
        _keycloak.Dispose();
    }

    [Fact]
    public async Task It_fetches_a_service_account_token_and_posts_the_creator_role_for_the_user()
    {
        var result = await AssignAsync();

        Assert.True(result.IsSuccess);
        var token = Assert.Single(_keycloak.Requests, r => r.Path.EndsWith("/protocol/openid-connect/token", StringComparison.Ordinal));
        Assert.Equal("/realms/printverse/protocol/openid-connect/token", token.Path);
        Assert.Equal("grant_type=client_credentials&client_id=printx-accounts&client_secret=test-secret", token.Body);
        var assign = Assert.Single(_keycloak.Requests, r => r.Path.Contains("/role-mappings/", StringComparison.Ordinal));
        Assert.Equal(HttpMethod.Post, assign.Method);
        Assert.Equal($"/admin/realms/printverse/users/{User}/role-mappings/realm", assign.Path);
        Assert.Equal("Bearer token-1", assign.Authorization);
        using var body = JsonDocument.Parse(assign.Body);
        var role = Assert.Single(body.RootElement.EnumerateArray());
        Assert.Equal(KeycloakAdminOptions.DefaultCreatorRoleId, role.GetProperty("id").GetString());
        Assert.Equal(RealmRoles.Creator, role.GetProperty("name").GetString());
    }

    [Fact]
    public async Task It_reuses_the_token_until_shortly_before_it_expires()
    {
        await AssignAsync();
        await AssignAsync();
        Assert.Equal(1, _keycloak.TokenRequests);

        _clock.Advance(TimeSpan.FromSeconds(300 - 30));
        await AssignAsync();

        Assert.Equal(2, _keycloak.TokenRequests);
        Assert.Equal("Bearer token-2", _keycloak.Requests[^1].Authorization);
    }

    [Fact]
    public async Task A_rejected_token_is_fetched_again_once_and_the_call_retried()
    {
        _keycloak.RejectNextAssignWith401 = true;

        var result = await AssignAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _keycloak.TokenRequests);
        Assert.Equal(2, _keycloak.Requests.Count(r => r.Path.Contains("/role-mappings/", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_second_401_is_a_misconfiguration_not_a_loop()
    {
        _keycloak.AssignStatus = HttpStatusCode.Unauthorized;

        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync());

        Assert.Equal(2, _keycloak.Requests.Count(r => r.Path.Contains("/role-mappings/", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task An_unknown_user_is_a_not_found_error()
    {
        _keycloak.AssignStatus = HttpStatusCode.NotFound;
        _keycloak.AssignBody = """{"error":"User not found"}""";

        var result = await AssignAsync();

        Assert.Equal(AccountsErrors.UserNotFound, result.Error);
    }

    [Fact]
    public async Task A_404_is_an_unknown_user_whatever_the_message_says()
    {
        _keycloak.AssignStatus = HttpStatusCode.NotFound;
        _keycloak.AssignBody = """{"error":"Utilisateur introuvable"}""";

        var result = await AssignAsync();

        Assert.Equal(AccountsErrors.UserNotFound, result.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task A_refused_call_is_a_misconfiguration_without_the_secret_in_the_message(HttpStatusCode status)
    {
        _keycloak.AssignStatus = status;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync());

        Assert.DoesNotContain("test-secret", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task A_server_error_is_an_unavailable_identity_provider(HttpStatusCode status)
    {
        _keycloak.AssignStatus = status;

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(() => AssignAsync());
    }

    [Fact]
    public async Task A_network_failure_is_an_unavailable_identity_provider()
    {
        _keycloak.Network = new HttpRequestException("connection refused");

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(() => AssignAsync());
    }

    [Fact]
    public async Task A_token_server_error_is_an_unavailable_identity_provider()
    {
        _keycloak.TokenStatus = HttpStatusCode.ServiceUnavailable;

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(() => AssignAsync());
    }

    [Fact]
    public async Task A_refused_token_request_is_a_misconfiguration_without_the_secret_in_the_message()
    {
        _keycloak.TokenStatus = HttpStatusCode.Unauthorized;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync());

        Assert.DoesNotContain("test-secret", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_secret_is_a_misconfiguration_and_nothing_is_sent()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => AssignAsync(secret: null));

        Assert.Empty(_keycloak.Requests);
    }

    [Fact]
    public async Task Only_the_creator_role_can_be_assigned()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => AssignAsync(role: RealmRoles.PrintXAdmin));

        Assert.Empty(_keycloak.Requests);
    }

    private async Task<Result> AssignAsync(string? secret = "test-secret", string role = RealmRoles.Creator)
    {
        // One token cache for the test, as in the host (a singleton); the client and the adapter are made per call.
        var options = Options.Create(new KeycloakAdminOptions { ClientSecret = secret });
        _tokens ??= new KeycloakAdminTokens(options, _clock);
        using var http = new HttpClient(_keycloak, disposeHandler: false) { BaseAddress = new Uri("http://keycloak.test/") };
        var admin = new KeycloakRoleAdmin(http, _tokens, options, NullLogger<KeycloakRoleAdmin>.Instance);
        return await admin.AssignRealmRoleAsync(User, role, TestContext.Current.CancellationToken);
    }

    private sealed record Seen(HttpMethod Method, string Path, string Body, string? Authorization);

    private sealed class StubKeycloak : HttpMessageHandler
    {
        private int _tokens;

        public List<Seen> Requests { get; } = [];

        public int TokenRequests => _tokens;

        public HttpStatusCode TokenStatus { get; set; } = HttpStatusCode.OK;

        public HttpStatusCode AssignStatus { get; set; } = HttpStatusCode.NoContent;

        public string AssignBody { get; set; } = string.Empty;

        public bool RejectNextAssignWith401 { get; set; }

        public Exception? Network { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new(request.Method, request.RequestUri!.AbsolutePath, body, request.Headers.Authorization?.ToString()));

            if (Network is not null)
            {
                throw Network;
            }

            if (request.RequestUri.AbsolutePath.EndsWith("/token", StringComparison.Ordinal))
            {
                if (TokenStatus != HttpStatusCode.OK)
                {
                    return new HttpResponseMessage(TokenStatus);
                }

                var token = $$"""{"access_token":"token-{{Interlocked.Increment(ref _tokens)}}","expires_in":300,"token_type":"Bearer"}""";
                return Json(HttpStatusCode.OK, token);
            }

            if (RejectNextAssignWith401)
            {
                RejectNextAssignWith401 = false;
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            return AssignBody.Length == 0 ? new HttpResponseMessage(AssignStatus) : Json(AssignStatus, AssignBody);
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")) };
    }
}
