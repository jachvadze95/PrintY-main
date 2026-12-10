using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Marketplace.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Marketplace.Infrastructure;

/// <summary>The Marketplace module (listings, search, licences, model purchases), registered in PrintX.Api's module list.</summary>
public sealed class MarketplaceModule : IModule
{
    public string Schema => MarketplaceDbContext.Schema;

    public Assembly ApplicationAssembly => Marketplace.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddMarketplaceInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<MarketplaceDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapMarketplaceEndpoints();
}
