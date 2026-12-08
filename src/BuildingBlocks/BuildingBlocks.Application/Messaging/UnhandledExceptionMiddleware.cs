using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using JasperFx.Core.Reflection;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Logs an exception escaping a handler, then lets it propagate unchanged so Wolverine's error policies
/// (retry, dead letter) still apply. Wired as an exception filter by <see cref="UnhandledExceptionFrame"/>.
/// </summary>
public static class UnhandledExceptionMiddleware
{
    /// <summary>
    /// Logs and returns <see langword="false"/>, so the exception filter never catches. Cancellation
    /// (<see cref="OperationCanceledException"/>, e.g. at shutdown) is not an error and is not logged.
    /// </summary>
    public static bool LogAndRethrow(Exception exception, Envelope envelope, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (exception is not OperationCanceledException)
        {
            PipelineLog.UnhandledException(logger, exception, envelope.MessageType, envelope.Id);
        }

        return false;
    }
}

/// <summary>Wraps the rest of the handler chain in <c>try { } catch when (LogAndRethrow(...)) { throw; }</c>.</summary>
internal sealed class UnhandledExceptionFrame() : Frame(isAsync: true)
{
    private Variable? _envelope;
    private Variable? _logger;

    public override IEnumerable<Variable> FindVariables(IMethodVariables chain)
    {
        _envelope = chain.FindVariable(typeof(Envelope));
        yield return _envelope;

        _logger = chain.FindVariable(typeof(ILogger));
        yield return _logger;
    }

    public override void GenerateCode(GeneratedMethod method, ISourceWriter writer)
    {
        var filter = $"{typeof(UnhandledExceptionMiddleware).FullNameInCode()}.{nameof(UnhandledExceptionMiddleware.LogAndRethrow)}";

        writer.Write("BLOCK:try");
        Next?.GenerateCode(method, writer);
        writer.FinishBlock();
        writer.Write($"BLOCK:catch (System.Exception unhandledException) when ({filter}(unhandledException, {_envelope!.Usage}, {_logger!.Usage}))");
        writer.Write("throw;");
        writer.FinishBlock();
    }
}
