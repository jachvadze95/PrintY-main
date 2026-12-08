using PrintY.SlicerWorker;
using ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSlicer(builder.Configuration);

await builder.Build().RunAsync();
