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

    public TimeSpan Lifetime { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Shifts <c>iat</c> and <c>nbf</c> from the issuer's current time (negative: issued in the past).</summary>
    public TimeSpan IssuedAtOffset { get; init; } = TimeSpan.Zero;

    /// <summary>Overrides <c>iss</c>; default is the issuer's authority.</summary>
    public string? Issuer { get; init; }

    /// <summary>Signs with a key the JWKS does not publish, under the published key id (a forged token).</summary>
    public bool SignWithForeignKey { get; init; }
}
