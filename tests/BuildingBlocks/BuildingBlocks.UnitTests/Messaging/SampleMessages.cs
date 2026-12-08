using System.Collections.Concurrent;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using FluentValidation;

namespace BuildingBlocks.UnitTests.Messaging;

// Public, because Wolverine's generated handler code references them.

/// <summary>Side-effect probe: every handler records the message it handled. Registered per test host.</summary>
public sealed class HandlerProbe
{
    private readonly ConcurrentQueue<object> _handled = new();

    public IReadOnlyCollection<object> Handled => [.. _handled];

    public void Record(object message) => _handled.Enqueue(message);
}

public sealed record CreateWidget(string Name);

public sealed class CreateWidgetValidator : AbstractValidator<CreateWidget>
{
    public CreateWidgetValidator() => RuleFor(x => x.Name).NotEmpty();
}

public static class CreateWidgetHandler
{
    public static Result<int> Handle(CreateWidget command, HandlerProbe probe)
    {
        probe.Record(command);
        return command.Name.Length;
    }
}

[RequiresAuthorization("admin")]
public sealed record DeleteWidget(int Id);

public static class DeleteWidgetHandler
{
    public static Result Handle(DeleteWidget command, HandlerProbe probe)
    {
        probe.Record(command);
        return Result.Success();
    }
}

[RequiresAuthorization]
public sealed record RenameWidget(string Name);

public static class RenameWidgetHandler
{
    public static Task<Result<string>> Handle(RenameWidget command, HandlerProbe probe)
    {
        probe.Record(command);
        return Task.FromResult<Result<string>>(command.Name);
    }
}

/// <summary>Cascading handler: returns a Result for the caller and a <see cref="WidgetShipped"/> event.</summary>
[RequiresAuthorization("user")]
public sealed record ShipWidget(string Name);

public sealed class ShipWidgetValidator : AbstractValidator<ShipWidget>
{
    public ShipWidgetValidator() => RuleFor(x => x.Name).NotEmpty();
}

public sealed record WidgetShipped(string Name);

public static class ShipWidgetHandler
{
    public static (Result, WidgetShipped) Handle(ShipWidget command, HandlerProbe probe)
    {
        probe.Record(command);
        return (Result.Success(), new WidgetShipped(command.Name));
    }
}

public static class WidgetShippedHandler
{
    public static void Handle(WidgetShipped message, HandlerProbe probe) => probe.Record(message);
}

public sealed record PingWidget;

public static class PingWidgetHandler
{
    public static void Handle(PingWidget command, HandlerProbe probe) => probe.Record(command);
}

public sealed record BreakWidget;

public static class BreakWidgetHandler
{
    public static Result Handle(BreakWidget command) => throw new InvalidOperationException("Widget broke.");
}

/// <summary>Misconfigured on purpose: requires authorization but returns nothing. Not found by convention.</summary>
[RequiresAuthorization]
public sealed record LaunchWidget;

public static class LaunchWidgetEndpoint
{
    public static void Handle(LaunchWidget command, HandlerProbe probe) => probe.Record(command);
}

/// <summary>Misconfigured on purpose: requires authorization but returns a plain Task. Not found by convention.</summary>
[RequiresAuthorization]
public sealed record DockWidget;

public static class DockWidgetEndpoint
{
    public static Task Handle(DockWidget command, HandlerProbe probe)
    {
        probe.Record(command);
        return Task.CompletedTask;
    }
}

/// <summary>Misconfigured on purpose: has a validator (no authorization) but returns nothing. Not found by convention.</summary>
public sealed record PaintWidget(string Colour);

public sealed class PaintWidgetValidator : AbstractValidator<PaintWidget>
{
    public PaintWidgetValidator() => RuleFor(x => x.Colour).NotEmpty();
}

public static class PaintWidgetEndpoint
{
    public static void Handle(PaintWidget command, HandlerProbe probe) => probe.Record(command);
}

/// <summary>Always rejected by its handler with a failed Result.</summary>
public sealed record InspectWidget(string Name);

public static class InspectWidgetHandler
{
    public const string RejectedCode = "Widget.InspectionRejected";

    public static Result Handle(InspectWidget command, HandlerProbe probe)
    {
        probe.Record(command);
        return Result.Failure(Error.Conflict(RejectedCode, "The inspection was rejected."));
    }
}
