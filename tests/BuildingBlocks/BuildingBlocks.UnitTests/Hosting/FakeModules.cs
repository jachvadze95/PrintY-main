using System.Reflection;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace BuildingBlocks.UnitTests.Hosting;

/// <summary>A module that registers its persistence as the add-module skill says.</summary>
internal sealed class RegisteringModule : IModule
{
    public string Schema => "fakes";

    public Assembly ApplicationAssembly => typeof(RegisteringModule).Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString) =>
        options.AddModuleDbContext<FakesDbContext>(connectionString, Schema, ApplicationAssembly);

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}

/// <summary>A module that forgets <c>AddModuleDbContext</c>.</summary>
internal sealed class ModuleWithoutPersistence : IModule
{
    public string Schema => "forgetful";

    public Assembly ApplicationAssembly => typeof(ModuleWithoutPersistence).Assembly;

    public void AddServices(IHostApplicationBuilder builder)
    {
    }

    public void ConfigureMessaging(WolverineOptions options, string connectionString)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}

internal sealed class FakesDbContext(DbContextOptions<FakesDbContext> options) : DbContext(options);
