using System.Net;
using System.Text.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;

namespace PrintY.Api.IntegrationTests;

/// <summary><c>GET /api/v1/me</c> accepts only <c>printy-api</c> tokens and returns the subject and realm roles.</summary>
public sealed class MeEndpointTests(PrintYApiFactory api)
{
    private const string Subject = "0b6f8e4c-2d1a-4f7e-9c3b-5a6d7e8f9a0b";

    [Fact]
    public async Task Request_without_a_token_gives_401_problem_with_code()
    {
        using var response = await api.GetAsync(CurrentUserEndpoint.Path);

        await ProblemAssert.HasCodeAsync(response, HttpStatusCode.Unauthorized, HttpErrorCodes.Unauthenticated);
    }

    [Fact]
    public async Task PrintX_api_token_gives_401_problem_with_code()
    {
        var token = api.Issuer.CreateUserToken(KeycloakAudiences.PrintXApi, Subject, RealmRoles.User);

        using var response = await api.GetAsync(CurrentUserEndpoint.Path, token);

        await ProblemAssert.HasCodeAsync(response, HttpStatusCode.Unauthorized, HttpErrorCodes.Unauthenticated);
    }

    [Fact]
    public async Task PrintY_api_token_gives_200_with_only_the_subject_and_the_sorted_realm_roles()
    {
        var token = api.Issuer.CreateUserToken(KeycloakAudiences.PrintYApi, Subject, RealmRoles.User, RealmRoles.Operator);

        using var response = await api.GetAsync(CurrentUserEndpoint.Path, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $$"""{"subject":"{{Subject}}","roles":["{{RealmRoles.Operator}}","{{RealmRoles.User}}"]}""",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}

internal static class ProblemAssert
{
    public static async Task HasCodeAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
    }
}
