using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Fleet.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Fleet.Infrastructure;

/// <summary>
/// The Fleet module (organizations, sites, printers; ADR 0007), registered in PrintY.Api's module list. The module's
/// composition root; the only type in Fleet.Infrastructure that uses Fleet.Endpoints.
/// </summary>
public sealed class FleetModule : IModule
{
    public string Schema => FleetDbContext.Schema;

    public Assembly ApplicationAssembly => Fleet.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddFleetInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<FleetDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapFleetEndpoints();
}
