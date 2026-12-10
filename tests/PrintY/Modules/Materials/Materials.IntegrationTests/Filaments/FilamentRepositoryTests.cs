using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Application.Security;
using Materials.Application.Filaments;
using Materials.Contracts;
using Materials.Domain;
using Materials.Domain.Filaments;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests.Filaments;

/// <summary><see cref="IFilamentRepository"/> as the host registers it, on the real database.</summary>
public sealed class FilamentRepositoryTests(MaterialsApiFactory api)
{
    [Fact]
    public async Task GetAsync_loads_a_stored_filament_with_every_field()
    {
        var organizationId = await api.CreateOrganizationAsync();
        using var added = await api.AddFilamentAsync(organizationId, FilamentApi.Filament("TPU"), api.Token(RealmRoles.PrintYAdmin));
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var id = FilamentId.From((await added.Content.ReadFromJsonAsync<FilamentBody>(TestContext.Current.CancellationToken))!.Id);

        var filament = await GetAsync(id);

        Assert.NotNull(filament);
        Assert.Equal(
            (id, FleetOrganizationId.From(organizationId), "Galaxy Black", "Prusament", "Black", Material.TPU, 1.75m, 215, 60, MaterialsApiFactory.Start),
            (filament.Id, filament.OrganizationId, filament.Name, filament.Brand, filament.Color, filament.Material, filament.Diameter, filament.Temperature, filament.BedTemperature, filament.CreatedAt));
    }

    [Fact]
    public async Task GetAsync_returns_null_for_an_unknown_filament()
    {
        Assert.Null(await GetAsync(FilamentId.New()));
    }

    private async Task<Filament?> GetAsync(FilamentId id)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IFilamentRepository>().GetAsync(id, TestContext.Current.CancellationToken);
    }
}
