using System.Reflection;
using Billing.Endpoints;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Billing.Infrastructure;

/// <summary>The Billing module (payments, credits, subscriptions, payouts), registered in PrintX.Api's module list.</summary>
public sealed class BillingModule : IModule
{
    public string Schema => BillingDbContext.Schema;

    public Assembly ApplicationAssembly => Billing.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddBillingInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<BillingDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapBillingEndpoints();
}
