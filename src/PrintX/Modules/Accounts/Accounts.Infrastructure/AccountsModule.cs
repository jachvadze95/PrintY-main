using System.Reflection;
using Accounts.Endpoints;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Accounts.Infrastructure;

/// <summary>The Accounts module (profiles, roles, own 3D generation provider keys), registered in PrintX.Api's module list.</summary>
public sealed class AccountsModule : IModule
{
    public string Schema => AccountsDbContext.Schema;

    public Assembly ApplicationAssembly => Accounts.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddAccountsInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<AccountsDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapAccountsEndpoints();
}
