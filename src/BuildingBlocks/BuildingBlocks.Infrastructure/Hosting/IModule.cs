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
    /// <remarks>
    /// The build starts the host once to write the OpenAPI document, with placeholder settings and no database or
    /// identity provider. Options validated at startup (<c>ValidateOnStart</c>) and hosted services must tolerate that
    /// run: no required setting without a default or placeholder, and nothing that connects to an external resource
    /// during startup. Otherwise <c>dotnet build</c> of the API host fails.
    /// </remarks>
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
