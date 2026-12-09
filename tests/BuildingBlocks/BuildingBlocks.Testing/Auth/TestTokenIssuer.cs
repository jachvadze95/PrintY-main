using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Testing.Auth;

/// <summary>
/// Stands in for the Keycloak <c>printverse</c> realm in host tests: an in-memory RSA signing key, OIDC metadata and JWKS
/// served by an in-process <see cref="HttpMessageHandler"/> (no network), and access tokens shaped like Keycloak's.
/// Token times come from the given <see cref="TimeProvider"/>; give the host the same one to drive expiry.
/// Safe to share between parallel tests.
/// Wire a host with <see cref="Configuration"/> and <see cref="TestTokenIssuerServiceCollectionExtensions.AddTestTokenIssuer"/>.
/// </summary>
public sealed class TestTokenIssuer : IDisposable
{
    public const string DefaultAuthority = "https://keycloak.test/realms/printverse";

    private const string KeyId = "test-signing-key";

    private readonly TimeProvider _timeProvider;
    private readonly RSA _signingKey = RSA.Create(2048);
    private readonly RSA _foreignKey = RSA.Create(2048);
    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public TestTokenIssuer(TimeProvider timeProvider, string authority = DefaultAuthority)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentException.ThrowIfNullOrWhiteSpace(authority);

        _timeProvider = timeProvider;
        Authority = authority.TrimEnd('/');

        // Generate both keys now. Windows creates an RSA key on its first use, and parallel tests racing on that
        // first use would each create their own, so some tokens were signed with a key the JWKS never publishes.
        _signingKey.ExportParameters(includePrivateParameters: false);
        _foreignKey.ExportParameters(includePrivateParameters: false);
    }

    /// <summary>The realm URL, also the <c>iss</c> of every token unless overridden.</summary>
    public string Authority { get; }

    /// <summary>Host configuration that points <c>AddKeycloakAuthentication</c> at this issuer.</summary>
    public IReadOnlyDictionary<string, string?> Configuration =>
        new Dictionary<string, string?> { ["Keycloak:Authority"] = Authority };

    /// <summary>Serves <c>/.well-known/openid-configuration</c> and the JWKS of this issuer in process.</summary>
    public HttpMessageHandler CreateBackchannelHandler() => new MetadataHandler(this);

    /// <summary>A user access token with the given realm roles.</summary>
    public string CreateUserToken(string audience, string subject, params string[] roles) =>
        CreateToken(new TestTokenRequest(audience) { Subject = subject, Roles = roles });

    /// <summary>
    /// A client-credentials token as Keycloak issues it with the <c>service_account</c> scope:
    /// <c>client_id</c>, <c>azp</c>, and the caller's <c>clientAddress</c> and <c>clientHost</c>.
    /// </summary>
    public string CreateServiceAccountToken(string audience, string clientId, string clientAddress) =>
        CreateToken(new TestTokenRequest(audience)
        {
            Subject = $"service-account-{clientId}",
            AuthorizedParty = clientId,
            Claims = new Dictionary<string, object>
            {
                ["client_id"] = clientId,
                ["clientAddress"] = clientAddress,
                ["clientHost"] = clientAddress,
            },
        });

    public string CreateToken(TestTokenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var issuedAt = _timeProvider.GetUtcNow().UtcDateTime + request.IssuedAtOffset;
        var claims = new Dictionary<string, object>
        {
            ["sub"] = request.Subject,
            ["azp"] = request.AuthorizedParty,
            ["typ"] = "Bearer",
            ["jti"] = Guid.NewGuid().ToString(),
        };
        if (request.Roles.Count > 0)
        {
            claims["realm_access"] = new Dictionary<string, object> { ["roles"] = request.Roles.ToArray() };
        }

        foreach (var (name, value) in request.Claims)
        {
            claims[name] = value;
        }

        return _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = request.Issuer ?? Authority,
            Audience = request.Audience,
            IssuedAt = issuedAt,
            NotBefore = issuedAt + request.NotBeforeOffset,
            Expires = issuedAt + request.Lifetime,
            Claims = claims,
            SigningCredentials = SigningCredentialsFor(request.Signing),
        });
    }

    private SigningCredentials? SigningCredentialsFor(TestTokenSigning signing) => signing switch
    {
        TestTokenSigning.RealmKey => new(new RsaSecurityKey(_signingKey) { KeyId = KeyId }, SecurityAlgorithms.RsaSha256),
        TestTokenSigning.ForeignKey => new(new RsaSecurityKey(_foreignKey) { KeyId = KeyId }, SecurityAlgorithms.RsaSha256),

        // Algorithm confusion: HMAC keyed with the realm's public modulus, which anyone can read from the JWKS.
        TestTokenSigning.Hs256WithPublicKey => new(
            new SymmetricSecurityKey(_signingKey.ExportParameters(includePrivateParameters: false).Modulus) { KeyId = KeyId },
            SecurityAlgorithms.HmacSha256),
        TestTokenSigning.AlgNone => null,
        _ => throw new ArgumentOutOfRangeException(nameof(signing), signing, null),
    };

    public void Dispose()
    {
        _signingKey.Dispose();
        _foreignKey.Dispose();
    }

    private Dictionary<string, object> Metadata() => new Dictionary<string, object>
    {
        ["issuer"] = Authority,
        ["jwks_uri"] = $"{Authority}/protocol/openid-connect/certs",
        ["authorization_endpoint"] = $"{Authority}/protocol/openid-connect/auth",
        ["token_endpoint"] = $"{Authority}/protocol/openid-connect/token",
        ["id_token_signing_alg_values_supported"] = new[] { SecurityAlgorithms.RsaSha256 },
    };

    private Dictionary<string, object> Jwks()
    {
        var parameters = _signingKey.ExportParameters(includePrivateParameters: false);
        return new Dictionary<string, object>
        {
            ["keys"] = new[]
            {
                new Dictionary<string, string>
                {
                    ["kty"] = "RSA",
                    ["use"] = "sig",
                    ["alg"] = SecurityAlgorithms.RsaSha256,
                    ["kid"] = KeyId,
                    ["n"] = Base64UrlEncoder.Encode(parameters.Modulus),
                    ["e"] = Base64UrlEncoder.Encode(parameters.Exponent),
                },
            },
        };
    }

    private sealed class MetadataHandler(TestTokenIssuer issuer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri?.GetLeftPart(UriPartial.Path);
            var body = url == $"{issuer.Authority}/.well-known/openid-configuration" ? issuer.Metadata()
                : url == $"{issuer.Authority}/protocol/openid-connect/certs" ? issuer.Jwks()
                : null;

            var response = body is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }
}
