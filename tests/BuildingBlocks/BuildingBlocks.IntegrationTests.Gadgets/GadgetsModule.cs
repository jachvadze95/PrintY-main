using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.IntegrationTests.Gadgets;

/// <summary>Event published by the widgets module and consumed here, in another module with its own schema.</summary>
public sealed record WidgetShipped(Guid EventId, Guid WidgetId, bool FailInConsumer = false);

/// <summary>Event consumed by both sample modules (fan-out).</summary>
public sealed record WidgetPinged(Guid EventId, Guid WidgetId);

public sealed class SimulatedConsumerFailureException(string message) : Exception(message);

public sealed class GadgetsDbContext(DbContextOptions<GadgetsDbContext> options) : DbContext(options)
{
    public const string Schema = "gadgets";

    public DbSet<WidgetShippedReceipt> Receipts => Set<WidgetShippedReceipt>();

    public DbSet<WidgetPingedReceipt> PingReceipts => Set<WidgetPingedReceipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<WidgetShippedReceipt>(e =>
        {
            e.ToTable("widget_shipped_receipts");
            e.HasKey(r => r.Id);
        });
        modelBuilder.Entity<WidgetPingedReceipt>(e =>
        {
            e.ToTable("widget_pinged_receipts");
            e.HasKey(r => r.Id);
        });
    }
}

/// <summary>One row per execution of the <see cref="WidgetShipped"/> handler, so duplicates would show up.</summary>
public sealed record WidgetShippedReceipt(Guid Id, Guid EventId, Guid WidgetId);

/// <summary>One row per execution of the gadgets <see cref="WidgetPinged"/> handler.</summary>
public sealed record WidgetPingedReceipt(Guid Id, Guid WidgetId);

public static class GadgetsWidgetPingedHandler
{
    /// <summary>The gadgets module's consumer of the fan-out event; the widgets module has the other one.</summary>
    public static void Handle(WidgetPinged message, GadgetsDbContext db) =>
        db.PingReceipts.Add(new WidgetPingedReceipt(Guid.CreateVersion7(), message.WidgetId));
}

public static class WidgetShippedHandler
{
    /// <summary>Deliberately not idempotent itself: the module's deduplication must stop a second delivery.</summary>
    public static async Task Handle(WidgetShipped message, GadgetsDbContext db, CancellationToken ct)
    {
        db.Receipts.Add(new WidgetShippedReceipt(Guid.CreateVersion7(), message.EventId, message.WidgetId));
        await db.SaveChangesAsync(ct);

        if (message.FailInConsumer)
        {
            throw new SimulatedConsumerFailureException($"Event {message.EventId} failed after saving.");
        }
    }
}
