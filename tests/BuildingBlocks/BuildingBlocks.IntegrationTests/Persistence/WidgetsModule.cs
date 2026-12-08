using BuildingBlocks.IntegrationTests.Gadgets;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>A minimal module: its own DbContext and schema, a command that publishes an event, and a consumer.</summary>
public sealed class WidgetsDbContext(DbContextOptions<WidgetsDbContext> options) : DbContext(options)
{
    public const string Schema = "widgets";

    public DbSet<Widget> Widgets => Set<Widget>();

    public DbSet<WidgetCreatedReceipt> Receipts => Set<WidgetCreatedReceipt>();

    public DbSet<WidgetPingReceipt> PingReceipts => Set<WidgetPingReceipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Widget>(e =>
        {
            e.ToTable("widgets");
            e.HasKey(w => w.Id);
        });
        modelBuilder.Entity<WidgetCreatedReceipt>(e =>
        {
            e.ToTable("widget_created_receipts");
            e.HasKey(r => r.Id);
        });
        modelBuilder.Entity<WidgetPingReceipt>(e =>
        {
            e.ToTable("widget_ping_receipts");
            e.HasKey(r => r.Id);
        });
    }
}

public sealed record Widget(Guid Id, string Name);

/// <summary>One row per execution of the <see cref="WidgetCreated"/> handler, so duplicates would show up.</summary>
public sealed record WidgetCreatedReceipt(Guid Id, Guid WidgetId);

/// <summary>One row per execution of the widgets <see cref="WidgetPinged"/> handler.</summary>
public sealed record WidgetPingReceipt(Guid Id, Guid WidgetId);

public sealed record CreateWidget(Guid Id, string Name, bool FailAfterSave = false);

public sealed record WidgetCreated(Guid WidgetId);

public sealed record ShipWidget(Guid WidgetId);

public sealed class SimulatedFailureException(string message) : Exception(message);

public static class CreateWidgetHandler
{
    /// <summary>Saves the widget and publishes the event, then optionally fails before the transaction commits.</summary>
    public static async Task Handle(CreateWidget command, WidgetsDbContext db, IMessageContext bus, CancellationToken ct)
    {
        db.Widgets.Add(new Widget(command.Id, command.Name));
        await bus.PublishAsync(new WidgetCreated(command.Id));
        await db.SaveChangesAsync(ct);

        if (command.FailAfterSave)
        {
            throw new SimulatedFailureException($"Widget {command.Id} failed after saving.");
        }
    }
}

public static class ShipWidgetHandler
{
    /// <summary>
    /// Saves the widget and publishes an event that the gadgets module (another assembly and schema) consumes,
    /// in one transaction on the widgets DbContext.
    /// </summary>
    public static WidgetShipped Handle(ShipWidget command, WidgetsDbContext db)
    {
        db.Widgets.Add(new Widget(command.WidgetId, "shipped"));
        return new WidgetShipped(Guid.CreateVersion7(), command.WidgetId);
    }
}

public static class WidgetCreatedHandler
{
    /// <summary>Deliberately not idempotent itself: the inbox must stop a redelivery of the same envelope.</summary>
    public static void Handle(WidgetCreated message, WidgetsDbContext db) =>
        db.Receipts.Add(new WidgetCreatedReceipt(Guid.CreateVersion7(), message.WidgetId));
}

public static class WidgetsWidgetPingedHandler
{
    /// <summary>The widgets module's consumer of the fan-out event; the gadgets module has the other one.</summary>
    public static void Handle(WidgetPinged message, WidgetsDbContext db) =>
        db.PingReceipts.Add(new WidgetPingReceipt(Guid.CreateVersion7(), message.WidgetId));
}
