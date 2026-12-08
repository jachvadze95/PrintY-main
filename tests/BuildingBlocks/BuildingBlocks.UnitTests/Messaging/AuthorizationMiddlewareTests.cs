using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Domain.Results;
using Wolverine;

namespace BuildingBlocks.UnitTests.Messaging;

public sealed class AuthorizationMiddlewareTests
{
    private readonly RecordingLogger _logger = new();

    [Fact]
    public void Message_without_a_requirement_continues_for_an_anonymous_caller()
    {
        var (continuation, outgoing) = AuthorizationMiddleware<CreateWidget, Result<int>>.Before(
            TestEnvelopes.AwaitedBy<Result<int>>(new CreateWidget("gear")), new FakeCurrentUser(isAuthenticated: false), _logger);

        Assert.Equal(HandlerContinuation.Continue, continuation);
        Assert.Empty(outgoing);
    }

    [Fact]
    public void Anonymous_caller_is_stopped_with_an_unauthorized_error()
    {
        var (continuation, outgoing) = AuthorizationMiddleware<RenameWidget, Result<string>>.Before(
            TestEnvelopes.AwaitedBy<Result<string>>(new RenameWidget("cog")), new FakeCurrentUser(isAuthenticated: false), _logger);

        Assert.Equal(HandlerContinuation.Stop, continuation);
        var result = Assert.IsType<Result<string>>(Assert.Single(outgoing));
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public void Caller_without_a_required_role_is_stopped_with_a_forbidden_error()
    {
        var (continuation, outgoing) = AuthorizationMiddleware<DeleteWidget, Result>.Before(
            TestEnvelopes.AwaitedBy<Result>(new DeleteWidget(7)), new FakeCurrentUser(isAuthenticated: true, "user"), _logger);

        Assert.Equal(HandlerContinuation.Stop, continuation);
        var result = Assert.IsType<Result>(Assert.Single(outgoing));
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public void Caller_with_a_required_role_continues()
    {
        var (continuation, _) = AuthorizationMiddleware<DeleteWidget, Result>.Before(
            TestEnvelopes.AwaitedBy<Result>(new DeleteWidget(7)), new FakeCurrentUser(isAuthenticated: true, "user", "admin"), _logger);

        Assert.Equal(HandlerContinuation.Continue, continuation);
    }

    [Fact]
    public void Authenticated_caller_continues_when_no_role_is_required()
    {
        var (continuation, _) = AuthorizationMiddleware<RenameWidget, Result<string>>.Before(
            TestEnvelopes.AwaitedBy<Result<string>>(new RenameWidget("cog")), new FakeCurrentUser(isAuthenticated: true), _logger);

        Assert.Equal(HandlerContinuation.Continue, continuation);
    }

    [Fact]
    public void Denied_message_no_caller_awaits_is_rejected_for_dead_lettering()
    {
        var exception = Assert.Throws<MessageRejectedException>(() => AuthorizationMiddleware<DeleteWidget, Result>.Before(
            new Envelope(new DeleteWidget(7)), new FakeCurrentUser(isAuthenticated: true, "user"), _logger));

        Assert.Equal(ErrorType.Forbidden, exception.Error.Type);
        Assert.DoesNotContain("7", exception.Message, StringComparison.Ordinal);
    }
}
