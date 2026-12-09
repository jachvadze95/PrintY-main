using System.Net.Http.Json;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using Fleet.Contracts;
using Fleet.Domain;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Fleet.IntegrationTests.Organizations;

/// <summary>
/// The <see cref="FindSite"/> contract query, as another PrintY module sends it: in process, with no caller identity,
/// because the calling module has authorized its own request.
/// </summary>
public sealed class FindSiteTests(FleetApiFactory api)
{
    [Fact]
    public async Task Finding_an_existing_site_returns_it_with_its_organization()
    {
        var organizationId = OrganizationId.From(await PostAsync("/api/v1/organizations", $"Farm {Guid.NewGuid()}"));
        var siteId = SiteId.From(await PostAsync($"/api/v1/organizations/{organizationId.Value}/sites", "Hall A"));

        var result = await FindAsync(siteId);

        Assert.Equal(new SiteSummary(siteId, organizationId, "Hall A"), result.Value);
    }

    [Fact]
    public async Task Finding_an_unknown_site_fails_with_not_found()
    {
        var result = await FindAsync(SiteId.New());

        Assert.Equal(FleetErrors.SiteNotFound, result.Error);
    }

    private async Task<Guid> PostAsync(string path, string name)
    {
        using var response = await api.SendAsync(
            new(HttpMethod.Post, path) { Content = JsonContent.Create(new { name }) }, api.Token(RealmRoles.PrintYAdmin));
        return (await response.Content.ReadFromJsonAsync<IdBody>(TestContext.Current.CancellationToken))!.Id;
    }

    private async Task<Result<SiteSummary>> FindAsync(SiteId id)
    {
        using var scope = api.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await bus.InvokeAsync<Result<SiteSummary>>(new FindSite(id), TestContext.Current.CancellationToken);
    }

    private sealed record IdBody(Guid Id);
}
