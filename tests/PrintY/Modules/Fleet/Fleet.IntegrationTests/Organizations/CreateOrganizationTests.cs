using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Application.Organizations;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Fleet.IntegrationTests.Organizations;

/// <summary><c>POST /api/v1/organizations</c> on the real host and database.</summary>
public sealed class CreateOrganizationTests(FleetApiFactory api)
{
    private const string Path = "/api/v1/organizations";

    [Fact]
    public async Task Creating_an_organization_returns_201_with_its_location_and_stores_it()
    {
        var name = $"Farm {Guid.NewGuid()}";

        using var response = await api.SendAsync(Post($"  {name}  "), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var id = body.RootElement.GetProperty("id").GetGuid();
        Assert.Equal($"{Path}/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(name, body.RootElement.GetProperty("name").GetString());
        Assert.Equal(FleetApiFactory.Start, body.RootElement.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(1, await api.OrganizationCountAsync(name));
    }

    [Fact]
    public async Task Creating_an_organization_without_a_name_returns_400()
    {
        using var response = await api.SendAsync(Post("   "), api.Token(RealmRoles.PrintYAdmin));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(ValidationMiddleware<object, Result>.ErrorCode, body.RootElement.GetProperty(ErrorProblemDetailsExtensions.CodeExtension).GetString());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("Name", out _));
    }

    [Fact]
    public async Task Creating_an_organization_without_a_token_returns_401()
    {
        using var response = await api.SendAsync(Post("Farm"), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RealmRoles.Operator)]
    [InlineData(RealmRoles.PrintXAdmin)]
    public async Task Creating_an_organization_without_the_PrintY_admin_role_returns_403(string role)
    {
        var name = $"Farm {Guid.NewGuid()}";

        using var response = await api.SendAsync(Post(name), api.Token(role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await api.OrganizationCountAsync(name));
    }

    [Fact]
    public async Task A_handler_that_fails_after_adding_an_organization_leaves_no_row()
    {
        var name = $"Farm {Guid.NewGuid()}";

        var result = await InvokeAsync(new RejectAfterAdd(name));

        Assert.Equal(RejectAfterAddHandler.Rejected, result.Error);
        Assert.Equal(0, await api.OrganizationCountAsync(name));
    }

    /// <summary>The control: the same handler shape that succeeds stores its row, without calling SaveChangesAsync.</summary>
    [Fact]
    public async Task A_handler_that_succeeds_after_adding_an_organization_stores_one_row()
    {
        var name = $"Farm {Guid.NewGuid()}";

        var result = await InvokeAsync(new AcceptAfterAdd(name));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, await api.OrganizationCountAsync(name));
    }

    private async Task<Result<OrganizationResponse>> InvokeAsync(object message)
    {
        using var scope = api.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result<OrganizationResponse>>(message, TestContext.Current.CancellationToken);
    }

    private static HttpRequestMessage Post(string name) =>
        new(HttpMethod.Post, Path) { Content = JsonContent.Create(new { name }) };
}
