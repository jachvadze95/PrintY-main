using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>A minimal module: its own DbContext and schema, a command that publishes an event, and a consumer.</summary>
public sealed class WidgetsDbContext(DbContextOptions<WidgetsDbContext> options) : DbContext(options)
{
    public const string Schema = "widgets";

    public DbSet<Widget> Widgets => Set<Widget>();

    public DbSet<WidgetCreatedReceipt> Receipts => Set<WidgetCreatedReceipt>();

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
    }
}

public sealed record Widget(Guid Id, string Name);

/// <summary>One row per execution of the <see cref="WidgetCreated"/> handler, so duplicates would show up.</summary>
public sealed record WidgetCreatedReceipt(Guid Id, Guid WidgetId);

public sealed record CreateWidget(Guid Id, string Name, bool FailAfterSave = false);

public sealed record WidgetCreated(Guid WidgetId);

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

public static class WidgetCreatedHandler
{
    /// <summary>Deliberately not idempotent itself: the inbox must stop a second delivery.</summary>
    public static void Handle(WidgetCreated message, WidgetsDbContext db) =>
        db.Receipts.Add(new WidgetCreatedReceipt(Guid.CreateVersion7(), message.WidgetId));
}
