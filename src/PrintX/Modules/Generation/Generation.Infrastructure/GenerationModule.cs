using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Generation.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace Generation.Infrastructure;

/// <summary>The Generation module (AI generation jobs, ADR 0006 and 0017), registered in PrintX.Api's module list.</summary>
public sealed class GenerationModule : IModule
{
    public string Schema => GenerationDbContext.Schema;

    public Assembly ApplicationAssembly => Generation.Application.AssemblyReference.Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddGenerationInfrastructure(builder.Configuration);
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<GenerationDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGenerationEndpoints();
}
