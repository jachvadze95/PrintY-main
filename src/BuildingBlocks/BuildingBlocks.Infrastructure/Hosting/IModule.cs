using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace BuildingBlocks.Infrastructure.Hosting;

/// <summary>
/// One module of a product API (PrintX.Api or PrintY.Api), registered in the host's module list and wired by
/// <see cref="ModuleHostExtensions.AddModuleHost{TBuilder}"/>. One <c>&lt;Module&gt;Module</c> class per module
/// (.claude/skills/add-module/SKILL.md).
/// </summary>
public interface IModule
{
    /// <summary>The module's database schema in lower snake case, for example <c>fleet</c>; also its name in errors.</summary>
    string Schema { get; }

    /// <summary>The module's Application assembly: its handlers and validators.</summary>
    Assembly ApplicationAssembly { get; }

    /// <summary>Registers the module's own services (options, adapters).</summary>
    void AddServices(IHostApplicationBuilder builder);

    /// <summary>
    /// Registers the module's persistence. Must call
    /// <c>options.AddModuleDbContext&lt;TDbContext&gt;(connectionString, Schema, ApplicationAssembly)</c>;
    /// the host fails at startup otherwise. The host has already added the module pipeline for <see cref="ApplicationAssembly"/>.
    /// </summary>
    void ConfigureMessaging(WolverineOptions options, string connectionString);

    /// <summary>Maps the module's <c>/api/v1/...</c> endpoint groups.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
