using Microsoft.Extensions.DependencyInjection.Extensions;
using PrintY.SlicerWorker.Processes;
using ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.TryAddSingleton<IProcessRunner, ProcessRunner>();

await builder.Build().RunAsync();
