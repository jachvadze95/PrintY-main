using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Hosting;
using PrintY.Api;
using ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddModuleHost(new ModuleHost(KeycloakAudiences.PrintYApi, PrintYModules.ConnectionName, typeof(Program).Assembly, PrintYModules.All, ContractEvents.All));

var app = builder.Build();
app.UseModuleHost();
app.MapDefaultEndpoints();
app.MapCurrentUserEndpoint();
app.Run();

/// <summary>Entry point; public for <c>WebApplicationFactory&lt;Program&gt;</c> in the integration tests.</summary>
public partial class Program;
