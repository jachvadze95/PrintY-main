using BuildingBlocks.Infrastructure.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace PrintX.Api.IntegrationTests;

/// <summary>The started PrintX.Api host runs the six PrintX modules, each in its own schema (#89).</summary>
public sealed class ModuleTests(PrintXApiFactory api)
{
    [Fact]
    public void Host_runs_the_six_PrintX_modules()
    {
        var catalog = api.Services.GetRequiredService<ModuleCatalog>();

        Assert.Equal(["accounts", "catalog", "generation", "marketplace", "orders", "billing"], catalog.Modules.Select(module => module.Schema));
    }

    [Theory]
    [InlineData("accounts")]
    [InlineData("catalog")]
    [InlineData("generation")]
    [InlineData("marketplace")]
    [InlineData("orders")]
    [InlineData("billing")]
    public async Task Startup_creates_the_module_schema_with_its_outbox_and_inbox_tables(string schema)
    {
        var tables = await TablesAsync(schema);

        Assert.Contains("wolverine_outgoing_envelopes", tables);
        Assert.Contains("wolverine_incoming_envelopes", tables);
    }

    private async Task<IReadOnlyList<string>> TablesAsync(string schema)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new NpgsqlConnection(api.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(
            "select table_name from information_schema.tables where table_schema = @schema",
            connection);
        command.Parameters.AddWithValue("schema", schema);

        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}
