using BuildingBlocks.Domain.Results;
using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.IntegrationTests.Gadgets;

/// <summary>Event published by the widgets module and consumed here, in another module with its own schema.</summary>
public sealed record WidgetShipped(Guid EventId, Guid WidgetId, bool FailInConsumer = false);

/// <summary>Event consumed by both sample modules (fan-out).</summary>
public sealed record WidgetPinged(Guid EventId, Guid WidgetId);

/// <summary>Event the gadgets consumer rejects with a failed Result when <see cref="Reject"/> is set.</summary>
public sealed record WidgetInspected(Guid EventId, Guid WidgetId, bool Reject = false);

/// <summary>Event the gadgets consumer, which uses no DbContext, rejects with a failed Result when <see cref="Reject"/> is set.</summary>
public sealed record WidgetAudited(Guid EventId, bool Reject = false);

/// <summary>Event consumed by both sample modules (fan-out); the gadgets consumer rejects it when asked.</summary>
public sealed record WidgetAssessed(Guid EventId, Guid WidgetId, bool RejectInGadgets = false);

public sealed class SimulatedConsumerFailureException(string message) : Exception(message);

public sealed class GadgetsDbContext(DbContextOptions<GadgetsDbContext> options) : DbContext(options)
{
    public const string Schema = "gadgets";

    public DbSet<WidgetShippedReceipt> Receipts => Set<WidgetShippedReceipt>();

    public DbSet<WidgetPingedReceipt> PingReceipts => Set<WidgetPingedReceipt>();

    public DbSet<WidgetInspectedReceipt> InspectedReceipts => Set<WidgetInspectedReceipt>();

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
        modelBuilder.Entity<WidgetInspectedReceipt>(e =>
        {
            e.ToTable("widget_inspected_receipts");
            e.HasKey(r => r.Id);
        });
    }
}

/// <summary>One row per execution of the <see cref="WidgetShipped"/> handler, so duplicates would show up.</summary>
public sealed record WidgetShippedReceipt(Guid Id, Guid EventId, Guid WidgetId);

/// <summary>One row per execution of the gadgets <see cref="WidgetPinged"/> handler.</summary>
public sealed record WidgetPingedReceipt(Guid Id, Guid WidgetId);

/// <summary>One row per committed execution of the <see cref="WidgetInspected"/> handler.</summary>
public sealed record WidgetInspectedReceipt(Guid Id, Guid WidgetId);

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

public static class WidgetInspectedHandler
{
    /// <summary>Saves a receipt, then rejects the event when asked: the receipt and the event-id claim must roll back.</summary>
    public static async Task<Result> Handle(WidgetInspected message, GadgetsDbContext db, CancellationToken ct)
    {
        db.InspectedReceipts.Add(new WidgetInspectedReceipt(Guid.CreateVersion7(), message.WidgetId));
        await db.SaveChangesAsync(ct);

        return message.Reject
            ? Result.Failure(Error.Conflict("Widget.InspectionRejected", "The inspection was rejected."))
            : Result.Success();
    }
}

public static class WidgetAuditedHandler
{
    /// <summary>
    /// No DbContext, so its event-id claim is written outside a transaction and given back only on failure: a failed
    /// Result must count as one.
    /// </summary>
    public static Result Handle(WidgetAudited message) =>
        message.Reject
            ? Result.Failure(Error.Conflict("Widget.AuditRejected", "The audit was rejected."))
            : Result.Success();
}

public static class GadgetsWidgetAssessedHandler
{
    /// <summary>The gadgets side of the fan-out: writes a receipt, then rejects when asked; the widgets side succeeds.</summary>
    public static Result Handle(WidgetAssessed message, GadgetsDbContext db)
    {
        db.InspectedReceipts.Add(new WidgetInspectedReceipt(Guid.CreateVersion7(), message.WidgetId));
        return message.RejectInGadgets
            ? Result.Failure(Error.Conflict("Widget.AssessmentRejected", "The assessment was rejected."))
            : Result.Success();
    }
}
