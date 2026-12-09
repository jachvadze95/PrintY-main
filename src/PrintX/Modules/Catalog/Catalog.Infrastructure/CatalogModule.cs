using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Catalog.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Catalog.Infrastructure;

/// <summary>The Catalog module (models, versions, files, folders, tags), registered in PrintX.Api's module list.</summary>
public sealed class CatalogModule : IModule
{
    public string Schema => CatalogDbContext.Schema;

    public Assembly ApplicationAssembly => Catalog.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddCatalogInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<CatalogDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapCatalogEndpoints();
}
