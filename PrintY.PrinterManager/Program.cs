
using PrintY.PrinterManager;
using PrintY.PrinterManager.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddApplication(builder.Configuration);

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage(); 
    app.UseSwagger();
    app.UseSwaggerUI();

    //Init Seed
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        var dbContextInitializer = services.GetRequiredService<PrinterDbContextInitializer>();
        await dbContextInitializer.InitializeAsync();
        await dbContextInitializer.SeedAsync();
    }
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
