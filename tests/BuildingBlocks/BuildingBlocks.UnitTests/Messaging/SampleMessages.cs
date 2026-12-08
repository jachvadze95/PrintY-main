using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using FluentValidation;

namespace BuildingBlocks.UnitTests.Messaging;

// Public, because Wolverine's generated handler code references them.
public sealed record CreateWidget(string Name);

public sealed class CreateWidgetValidator : AbstractValidator<CreateWidget>
{
    public CreateWidgetValidator() => RuleFor(x => x.Name).NotEmpty();
}

public static class CreateWidgetHandler
{
    public static Result<int> Handle(CreateWidget command) => command.Name.Length;
}

[RequiresAuthorization("admin")]
public sealed record DeleteWidget(int Id);

public static class DeleteWidgetHandler
{
    public static Result Handle(DeleteWidget command) => Result.Success();
}

[RequiresAuthorization]
public sealed record RenameWidget(string Name);

public static class RenameWidgetHandler
{
    public static Result<string> Handle(RenameWidget command) => command.Name;
}

public sealed record PingWidget;

public static class PingWidgetHandler
{
    public static void Handle(PingWidget command)
    {
    }
}

public sealed record BreakWidget;

public static class BreakWidgetHandler
{
    public static Result Handle(BreakWidget command) => throw new InvalidOperationException("Widget broke.");
}
