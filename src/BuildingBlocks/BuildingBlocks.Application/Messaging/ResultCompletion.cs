using System.Reflection;
using BuildingBlocks.Domain.Results;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using JasperFx.Core.Reflection;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Util;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Handles a <see cref="Result"/> returned by a handler, in place of Wolverine's default of cascading it as a message.
/// A Result is a response, never a message: it goes to the caller that awaits it (<c>InvokeAsync&lt;T&gt;</c> or a
/// request/reply) and is never published. A failed Result undoes the handler like an exception does: the handler's
/// transaction rolls back (its DbContext changes, its outbox rows and its event-id claim) and every message it
/// published, sent or cascaded is discarded (docs/standards/coding.md, rule 6). A failed Result no caller awaits (the
/// message came from a queue) is logged as a warning, neither retried nor dead-lettered: it is an expected outcome.
/// </summary>
public static class ResultCompletion
{
    /// <summary>
    /// Wolverine's internal <c>Envelope.ResponseType</c>: the type an <c>InvokeAsync&lt;T&gt;</c> caller awaits. Read
    /// through a delegate built once; if a Wolverine upgrade removes it, host startup fails (<see cref="EnsureSupported"/>).
    /// </summary>
    private static readonly Func<Envelope, Type?> _awaitedResponseType = typeof(Envelope)
        .GetProperty("ResponseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetMethod
        ?.CreateDelegate<Func<Envelope, Type?>>()
        ?? throw new InvalidOperationException("Wolverine's Envelope.ResponseType was not found; update ResultCompletion.");

    /// <summary>Completes the handler's <paramref name="result"/>; <see langword="true"/> when the chain must stop.</summary>
    public static async Task<bool> StopAsync(Result result, MessageContext context, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        var awaited = IsAwaitedByCaller(context.Envelope, result.GetType());
        if (result.IsFailure)
        {
            if (context.Transaction is { } transaction)
            {
                await transaction.RollbackAsync().ConfigureAwait(false);
            }

            await context.ClearAllAsync().ConfigureAwait(false);

            if (!awaited)
            {
                PipelineLog.FailedResultNotAwaited(
                    logger, context.Envelope?.MessageType, context.Envelope?.Id ?? Guid.Empty, result.Error.Type, result.Error.Code);
            }
        }

        if (awaited)
        {
            await context.EnqueueCascadingAsync(result).ConfigureAwait(false);
        }

        return result.IsFailure;
    }

    /// <summary>Resolves the Wolverine internals this class reads, so a Wolverine upgrade that removes them fails at startup.</summary>
    internal static void EnsureSupported() => GC.KeepAlive(_awaitedResponseType);

    /// <summary>Does the sender of <paramref name="envelope"/> wait for a response of <paramref name="responseType"/>?</summary>
    internal static bool IsAwaitedByCaller(Envelope? envelope, Type responseType) =>
        envelope is not null
        && ((_awaitedResponseType(envelope)?.IsAssignableFrom(responseType) ?? false)
            || string.Equals(envelope.ReplyRequested, responseType.ToMessageTypeName(), StringComparison.Ordinal));
}

/// <summary>
/// Generates <c>if (await ResultCompletion.StopAsync(result, context)) return;</c> for a returned Result. A chain whose
/// event-id claim is not held by its transaction (a handler without a DbContext) gives the claim back only when the
/// handler threw, so on a failed Result the frame also raises Wolverine's "threw" flag before returning.
/// </summary>
internal sealed class ResultCompletionFrame(Variable result) : Frame(isAsync: true)
{
    /// <summary>
    /// Wolverine's internal frame that gives an event-id claim back when the handler threw, and the public name of the
    /// flag it reads. Looked up once; if a Wolverine upgrade renames them, the host fails at startup instead of keeping claims.
    /// </summary>
    private static readonly Type _releaseOnThrowFrame = typeof(Envelope).Assembly
        .GetType("Wolverine.Persistence.Codegen.ReleaseDeduplicationIdOnFailureFrame", throwOnError: true)!;

    private static readonly string _threwFlag = (string)_releaseOnThrowFrame
        .GetField("ThrewFlag", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null)!;

    private Variable? _context;
    private Variable? _logger;

    public override IEnumerable<Variable> FindVariables(IMethodVariables chain)
    {
        yield return result;

        _context = chain.FindVariable(typeof(MessageContext));
        yield return _context;

        _logger = chain.FindVariable(typeof(ILogger));
        yield return _logger;
    }

    public override void GenerateCode(GeneratedMethod method, ISourceWriter writer)
    {
        var stop = $"{typeof(ResultCompletion).FullNameInCode()}.{nameof(ResultCompletion.StopAsync)}";
        var releasesClaimOnlyOnThrow = method.Frames.Any(_releaseOnThrowFrame.IsInstanceOfType);

        writer.WriteComment("A Result is a response, never a message; a failed Result rolls back and discards outgoing messages");
        writer.Write($"BLOCK:if (await {stop}({result.Usage}, {_context!.Usage}, {_logger!.Usage}).ConfigureAwait(false))");
        if (releasesClaimOnlyOnThrow)
        {
            writer.Write($"{_threwFlag} = true;");
        }

        writer.Write("return;");
        writer.FinishBlock();
        Next?.GenerateCode(method, writer);
    }
}
