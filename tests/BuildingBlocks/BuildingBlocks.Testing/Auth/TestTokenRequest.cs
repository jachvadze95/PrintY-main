namespace BuildingBlocks.Testing.Auth;

/// <summary>What a test token carries. The defaults make a valid user access token for <see cref="Audience"/>.</summary>
public sealed record TestTokenRequest(string Audience)
{
    public string Subject { get; init; } = "5f0c2a52-6a0e-4c43-9d3b-7a1b2c3d4e5f";

    /// <summary>The client the token was issued to (<c>azp</c>).</summary>
    public string AuthorizedParty { get; init; } = "printx-web";

    /// <summary>Realm roles, issued as <c>realm_access.roles</c>. Empty means no <c>realm_access</c> claim.</summary>
    public IReadOnlyList<string> Roles { get; init; } = [];

    /// <summary>Further claims, added as issued (overrides a standard claim of the same name).</summary>
    public IReadOnlyDictionary<string, object> Claims { get; init; } = new Dictionary<string, object>();

    /// <summary>From <c>iat</c> to <c>exp</c>. <see langword="null"/> issues a token without <c>exp</c>.</summary>
    public TimeSpan? Lifetime { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Shifts <c>iat</c> and <c>nbf</c> from the issuer's current time (negative: issued in the past).</summary>
    public TimeSpan IssuedAtOffset { get; init; } = TimeSpan.Zero;

    /// <summary>Shifts <c>nbf</c> from <c>iat</c> (positive: not valid yet when issued).</summary>
    public TimeSpan NotBeforeOffset { get; init; } = TimeSpan.Zero;

    /// <summary>Overrides <c>iss</c>; default is the issuer's authority.</summary>
    public string? Issuer { get; init; }

    public TestTokenSigning Signing { get; init; } = TestTokenSigning.RealmKey;
}

/// <summary>How a test token is signed. Everything but <see cref="RealmKey"/> is a forgery the API must reject.</summary>
public enum TestTokenSigning
{
    /// <summary>RS256 with the key the JWKS publishes.</summary>
    RealmKey,

    /// <summary>RS256 with a key the JWKS does not publish, under the published key id.</summary>
    ForeignKey,

    /// <summary>HS256 keyed with the realm's public RSA modulus (algorithm confusion).</summary>
    Hs256WithPublicKey,

    /// <summary><c>alg: none</c>, no signature.</summary>
    AlgNone,
}
