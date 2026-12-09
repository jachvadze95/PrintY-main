using System.Security.Claims;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Auth;
using Microsoft.AspNetCore.Http;

namespace BuildingBlocks.UnitTests.Auth;

public sealed class HttpContextCurrentUserTests
{
    [Fact]
    public void AuthenticatedUser_ExposesSubjectAndRoles()
    {
        var currentUser = CurrentUser(new ClaimsIdentity(
            [new Claim(KeycloakClaimTypes.Subject, "abc"), new Claim(ClaimTypes.Role, RealmRoles.Creator)],
            "Bearer",
            KeycloakClaimTypes.Subject,
            ClaimTypes.Role));

        Assert.True(currentUser.IsAuthenticated);
        Assert.Equal("abc", currentUser.Subject);
        Assert.True(currentUser.IsInRole(RealmRoles.Creator));
        Assert.False(currentUser.IsInRole(RealmRoles.PrintXAdmin));
    }

    [Fact]
    public void UnauthenticatedUser_HasNoSubjectAndNoRoles()
    {
        var currentUser = CurrentUser(new ClaimsIdentity(
            [new Claim(KeycloakClaimTypes.Subject, "abc"), new Claim(ClaimTypes.Role, RealmRoles.PrintXAdmin)]));

        Assert.False(currentUser.IsAuthenticated);
        Assert.Null(currentUser.Subject);
        Assert.False(currentUser.IsInRole(RealmRoles.PrintXAdmin));
    }

    [Fact]
    public void NoHttpContext_IsUnauthenticated()
    {
        var currentUser = new HttpContextCurrentUser(new HttpContextAccessor());

        Assert.False(currentUser.IsAuthenticated);
        Assert.Null(currentUser.Subject);
        Assert.False(currentUser.IsInRole(RealmRoles.User));
    }

    private static HttpContextCurrentUser CurrentUser(ClaimsIdentity identity) =>
        new(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } });
}
