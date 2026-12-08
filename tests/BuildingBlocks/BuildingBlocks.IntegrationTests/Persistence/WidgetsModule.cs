using BuildingBlocks.Domain.Identifiers;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Persistence;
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

    public DbSet<Sprocket> Sprockets => Set<Sprocket>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.MapStronglyTypedIds(typeof(SprocketId).Assembly);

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
        modelBuilder.Entity<Sprocket>(e =>
        {
            e.ToTable("sprockets");
            e.HasKey(s => s.Id);
            e.HasOne<Sprocket>().WithMany().HasForeignKey(s => s.ParentId);
        });
    }
}

/// <summary>A typed ID mapped to <c>uuid</c> by the convention alone, with no per-ID configuration.</summary>
public readonly record struct SprocketId(Guid Value) : IStronglyTypedId<SprocketId>
{
    public static SprocketId From(Guid value) => new(value);

    public static SprocketId New() => StronglyTypedId.New<SprocketId>();
}

/// <summary>An entity keyed by a typed ID, with a nullable typed foreign key to another sprocket.</summary>
public sealed record Sprocket(SprocketId Id, string Name, SprocketId? ParentId = null);

/// <summary>Creates a sprocket and announces it with an event that carries its typed ID.</summary>
public sealed record CreateSprocket(SprocketId Id, string Name);

/// <summary>A module-internal event with a typed ID property, stored in the inbox through the host's serializer.</summary>
public sealed record SprocketCreated(SprocketId SprocketId, string Name);

public sealed record Widget(Guid Id, string Name);

/// <summary>One row per execution of the <see cref="WidgetCreated"/> handler, so duplicates would show up.</summary>
public sealed record WidgetCreatedReceipt(Guid Id, Guid WidgetId);

/// <summary>One row per execution of the widgets <see cref="WidgetPinged"/> handler.</summary>
public sealed record WidgetPingReceipt(Guid Id, Guid WidgetId);

public sealed record CreateWidget(Guid Id, string Name, bool FailAfterSave = false);

public sealed record WidgetCreated(Guid WidgetId);

public sealed record ShipWidget(Guid WidgetId);

/// <summary>Rejected by its handler with a failed Result after changing state and publishing.</summary>
public sealed record RejectWidget(Guid Id, bool SaveBeforeRejecting = false);

/// <summary>Rejected by its handler with a failed Result that cascades an event next to it.</summary>
public sealed record RejectWidgetCascading(Guid Id);

/// <summary>Like <see cref="RejectWidgetCascading"/>, with the event before the Result in the returned tuple.</summary>
public sealed record RejectWidgetCascadingEventFirst(Guid Id);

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

public static class CreateSprocketHandler
{
    public static SprocketCreated Handle(CreateSprocket command, WidgetsDbContext db)
    {
        db.Sprockets.Add(new Sprocket(command.Id, command.Name));
        return new SprocketCreated(command.Id, command.Name);
    }
}

public static class SprocketCreatedHandler
{
    /// <summary>Adds a child of the announced sprocket, so the consumer's use of the typed ID is visible.</summary>
    public static void Handle(SprocketCreated message, WidgetsDbContext db) =>
        db.Sprockets.Add(new Sprocket(SprocketId.New(), $"{message.Name} child", message.SprocketId));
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

public static class RejectWidgetHandler
{
    public static readonly Error Rejected = Error.Conflict("Widget.Rejected", "The widget was rejected.");

    /// <summary>Changes state and publishes, optionally saves, then rejects: none of it may survive.</summary>
    public static async Task<Result> Handle(RejectWidget command, WidgetsDbContext db, IMessageContext bus, CancellationToken ct)
    {
        db.Widgets.Add(new Widget(command.Id, "rejected"));
        await bus.PublishAsync(new WidgetCreated(command.Id));
        if (command.SaveBeforeRejecting)
        {
            await db.SaveChangesAsync(ct);
        }

        return Result.Failure(Rejected);
    }
}

public static class RejectWidgetCascadingHandler
{
    public static (Result, WidgetCreated) Handle(RejectWidgetCascading command, WidgetsDbContext db)
    {
        db.Widgets.Add(new Widget(command.Id, "rejected"));
        return (Result.Failure(RejectWidgetHandler.Rejected), new WidgetCreated(command.Id));
    }
}

public static class RejectWidgetCascadingEventFirstHandler
{
    /// <summary>The event's cascade runs before the Result is completed, so it must be discarded after the fact.</summary>
    public static (WidgetCreated, Result) Handle(RejectWidgetCascadingEventFirst command, WidgetsDbContext db)
    {
        db.Widgets.Add(new Widget(command.Id, "rejected"));
        return (new WidgetCreated(command.Id), Result.Failure(RejectWidgetHandler.Rejected));
    }
}

public static class WidgetsWidgetAssessedHandler
{
    /// <summary>The widgets side of the fan-out: always succeeds.</summary>
    public static void Handle(WidgetAssessed message, WidgetsDbContext db) =>
        db.PingReceipts.Add(new WidgetPingReceipt(Guid.CreateVersion7(), message.WidgetId));
}
