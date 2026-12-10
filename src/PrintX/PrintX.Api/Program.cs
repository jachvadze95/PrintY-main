using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Hosting;
using BuildingBlocks.Infrastructure.Messaging;
using PrintX.Api;
using ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintXApi, PrintXModules.ConnectionName, typeof(Program).Assembly, PrintXModules.All, ContractEvents.All, IntegrationEventBroker.PrintX));

var app = builder.Build();
app.UseModuleHost();
app.MapDefaultEndpoints();
app.MapCurrentUserEndpoint();
app.Run();

/// <summary>Entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
