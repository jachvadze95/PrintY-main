using System.Security.Claims;
using BuildingBlocks.Infrastructure.Auth;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BuildingBlocks.UnitTests.Auth;

public sealed class RealmRoleClaimsTests
{
    [Fact]
    public void Map_RealmAccessRoles_BecomeRoleClaims()
    {
        var identity = Identity(new Claim(KeycloakClaimTypes.RealmAccess, """{"roles":["user","admin"]}""", JsonClaimValueTypes.Json));

        RealmRoleClaims.Map(identity);

        Assert.Equal(["user", "admin"], identity.FindAll(identity.RoleClaimType).Select(claim => claim.Value));
    }

    [Fact]
    public void Map_RoleClaimFromElsewhere_IsDropped()
    {
        var identity = Identity(
            new Claim(ClaimTypes.Role, "admin"),
            new Claim(KeycloakClaimTypes.RealmAccess, """{"roles":["user"]}""", JsonClaimValueTypes.Json));

        RealmRoleClaims.Map(identity);

        Assert.Equal(["user"], identity.FindAll(identity.RoleClaimType).Select(claim => claim.Value));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""["admin"]""")]
    [InlineData("""{"roles":"admin"}""")]
    [InlineData("""{"roles":[1, null, ""]}""")]
    [InlineData("""{"resource_access":{"roles":["admin"]}}""")]
    public void Map_MalformedRealmAccess_GivesNoRoles(string realmAccess)
    {
        var identity = Identity(new Claim(KeycloakClaimTypes.RealmAccess, realmAccess, JsonClaimValueTypes.Json));

        RealmRoleClaims.Map(identity);

        Assert.Empty(identity.FindAll(identity.RoleClaimType));
    }

    [Fact]
    public void Map_RealmAccessAsPlainString_GivesNoRoles()
    {
        var identity = Identity(new Claim(KeycloakClaimTypes.RealmAccess, """{"roles":["admin"]}""", ClaimValueTypes.String));

        RealmRoleClaims.Map(identity);

        Assert.Empty(identity.FindAll(identity.RoleClaimType));
    }

    [Fact]
    public void Map_NoRealmAccess_GivesNoRoles()
    {
        var identity = Identity(new Claim(KeycloakClaimTypes.Subject, "abc"));

        RealmRoleClaims.Map(identity);

        Assert.Empty(identity.FindAll(identity.RoleClaimType));
    }

    private static ClaimsIdentity Identity(params Claim[] claims) =>
        new(claims, "test", KeycloakClaimTypes.Subject, ClaimTypes.Role);
}
