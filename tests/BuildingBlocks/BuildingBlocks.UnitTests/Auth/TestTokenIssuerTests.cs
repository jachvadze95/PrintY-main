using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Testing.Auth;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.UnitTests.Auth;

/// <summary>
/// The test issuer is shared by parallel tests (one API host per test assembly). Windows generates an RSA key on its
/// first use, and threads racing on that first use each generate their own; tokens signed with the lost keys failed
/// signature validation (IDX10511).
/// </summary>
public sealed class TestTokenIssuerTests
{
    [Fact]
    public async Task Tokens_created_in_parallel_by_a_new_issuer_are_all_signed_with_the_published_key()
    {
        using var issuer = new TestTokenIssuer(TimeProvider.System);

        var tokens = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(i => Task.Run(() => issuer.CreateUserToken(KeycloakAudiences.PrintYApi, $"subject-{i}"))));

        var parameters = new TokenValidationParameters
        {
            ValidateAudience = false,
            ValidateIssuer = false,
            ValidateLifetime = false,
            IssuerSigningKeys = await PublishedKeysAsync(issuer),
        };
        var results = await Task.WhenAll(tokens.Select(token => new JsonWebTokenHandler().ValidateTokenAsync(token, parameters)));
        Assert.All(results, result => Assert.True(result.IsValid, result.Exception?.Message));
    }

    private static async Task<IList<SecurityKey>> PublishedKeysAsync(TestTokenIssuer issuer)
    {
        using var client = new HttpClient(issuer.CreateBackchannelHandler());
        var jwks = await client.GetStringAsync(new Uri($"{issuer.Authority}/protocol/openid-connect/certs"), TestContext.Current.CancellationToken);
        return new JsonWebKeySet(jwks).GetSigningKeys();
    }
}
