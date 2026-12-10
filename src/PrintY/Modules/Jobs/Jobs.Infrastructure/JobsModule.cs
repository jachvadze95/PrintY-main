using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Jobs.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Jobs.Infrastructure;

/// <summary>
/// The Jobs module (print job lifecycle), registered in PrintY.Api's module list. The module's
/// composition root; the only type in Jobs.Infrastructure that uses Jobs.Endpoints.
/// </summary>
public sealed class JobsModule : IModule
{
    public string Schema => JobsDbContext.Schema;

    public Assembly ApplicationAssembly => Jobs.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddJobsInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<JobsDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapJobsEndpoints();
}
