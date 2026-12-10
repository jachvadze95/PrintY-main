using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Storage;
using PrintY.Api;
using ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintYApi, PrintYModules.ConnectionName, typeof(Program).Assembly, PrintYModules.All, ContractEvents.All, IntegrationEventBroker.PrintY));

// Model files of print jobs (ADR 0014). A host resource, not a module's: several modules and processes share the root.
builder.Services.AddFileStorage(builder.Configuration);

var app = builder.Build();
app.UseModuleHost();
app.MapDefaultEndpoints();
app.MapCurrentUserEndpoint();
app.Run();

/// <summary>Entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
