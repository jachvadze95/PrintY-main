using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Orders.Endpoints;
using Wolverine;

namespace Orders.Infrastructure;

/// <summary>The Orders module (print orders, quotes, status from PrintY), registered in PrintX.Api's module list.</summary>
public sealed class OrdersModule : IModule
{
    public string Schema => OrdersDbContext.Schema;

    public Assembly ApplicationAssembly => Orders.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddOrdersInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<OrdersDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapOrdersEndpoints();
}
