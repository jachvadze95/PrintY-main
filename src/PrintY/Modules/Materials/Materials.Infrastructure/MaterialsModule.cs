using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Materials.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Materials.Infrastructure;

/// <summary>
/// The Materials module (filament types, spools, stock, usage), registered in PrintY.Api's module list. The module's
/// composition root; the only type in Materials.Infrastructure that uses Materials.Endpoints.
/// </summary>
public sealed class MaterialsModule : IModule
{
    public string Schema => MaterialsDbContext.Schema;

    public Assembly ApplicationAssembly => Materials.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddMaterialsInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<MaterialsDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapMaterialsEndpoints();
}
