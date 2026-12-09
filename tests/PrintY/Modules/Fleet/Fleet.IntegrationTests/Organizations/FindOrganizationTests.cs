using System.Net.Http.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using Fleet.Contracts;
using Fleet.Domain;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Fleet.IntegrationTests.Organizations;

/// <summary>
/// The <see cref="FindOrganization"/> contract query, as another PrintY module sends it: in process, with no caller
/// identity, because the calling module has authorized its own request.
/// </summary>
public sealed class FindOrganizationTests(FleetApiFactory api)
{
    [Fact]
    public async Task Finding_an_existing_organization_returns_its_summary()
    {
        var name = $"Farm {Guid.NewGuid()}";
        using var created = await api.SendAsync(
            new(HttpMethod.Post, "/api/v1/organizations") { Content = JsonContent.Create(new { name }) }, api.Token(RealmRoles.PrintYAdmin));
        var id = OrganizationId.From((await created.Content.ReadFromJsonAsync<CreatedBody>(TestContext.Current.CancellationToken))!.Id);

        var result = await FindAsync(id);

        Assert.Equal(new OrganizationSummary(id, name), result.Value);
    }

    [Fact]
    public async Task Finding_an_unknown_organization_fails_with_not_found()
    {
        var result = await FindAsync(OrganizationId.New());

        Assert.Equal(FleetErrors.OrganizationNotFound, result.Error);
    }

    private async Task<Result<OrganizationSummary>> FindAsync(OrganizationId id)
    {
        using var scope = api.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result<OrganizationSummary>>(new FindOrganization(id), TestContext.Current.CancellationToken);
    }

    private sealed record CreatedBody(Guid Id);
}
