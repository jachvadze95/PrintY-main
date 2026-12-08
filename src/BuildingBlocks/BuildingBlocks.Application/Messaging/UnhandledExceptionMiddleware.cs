using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using JasperFx.Core.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Logs an exception escaping a handler, then lets it propagate unchanged so Wolverine's error policies
/// (retry, dead letter) still apply. Wired as an exception filter by <see cref="PipelineScopeFrame"/>.
/// </summary>
public static class UnhandledExceptionMiddleware
{
    /// <summary>
    /// Logs and returns <see langword="false"/>, so the exception filter never catches. Logs once per message: on its
    /// first attempt, not again on each retry. Not logged here: cancellation (<see cref="OperationCanceledException"/>,
    /// e.g. at shutdown), which is not an error, and <see cref="MessageRejectedException"/>, which the authorization or
    /// validation middleware has already logged.
    /// </summary>
    public static bool LogAndRethrow(Exception exception, Envelope envelope, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (exception is not (OperationCanceledException or MessageRejectedException) && envelope.Attempts <= 1)
        {
            PipelineLog.UnhandledException(logger, exception, envelope.MessageType, envelope.Id);
        }

        return false;
    }
}

/// <summary>
/// Wraps the rest of the handler chain in <c>try { } catch when (LogAndRethrow(...)) { throw; } finally { }</c>. The
/// finally block runs <see cref="PerformanceMiddleware.After"/> and <see cref="LoggingMiddleware.After"/>, so the
/// slow-handler check and the <c>Handled</c> log also happen when the pipeline stops the handler (denied, invalid,
/// failed Result) or the handler throws.
/// </summary>
internal sealed class PipelineScopeFrame() : Frame(isAsync: true)
{
    private Variable? _envelope;
    private Variable? _logger;
    private Variable? _started;
    private Variable? _timeProvider;
    private Variable? _options;

    public override IEnumerable<Variable> FindVariables(IMethodVariables chain)
    {
        _envelope = chain.FindVariable(typeof(Envelope));
        yield return _envelope;

        _logger = chain.FindVariable(typeof(ILogger));
        yield return _logger;

        _started = chain.FindVariable(typeof(HandlerStartTimestamp));
        yield return _started;

        _timeProvider = chain.FindVariable(typeof(TimeProvider));
        yield return _timeProvider;

        _options = chain.FindVariable(typeof(IOptions<MessagingPipelineOptions>));
        yield return _options;
    }

    public override void GenerateCode(GeneratedMethod method, ISourceWriter writer)
    {
        var filter = $"{typeof(UnhandledExceptionMiddleware).FullNameInCode()}.{nameof(UnhandledExceptionMiddleware.LogAndRethrow)}";
        var performance = $"{typeof(PerformanceMiddleware).FullNameInCode()}.{nameof(PerformanceMiddleware.After)}";
        var logging = $"{typeof(LoggingMiddleware).FullNameInCode()}.{nameof(LoggingMiddleware.After)}";

        writer.Write("BLOCK:try");
        Next?.GenerateCode(method, writer);
        writer.FinishBlock();
        writer.Write($"BLOCK:catch (System.Exception unhandledException) when ({filter}(unhandledException, {_envelope!.Usage}, {_logger!.Usage}))");
        writer.Write("throw;");
        writer.FinishBlock();
        writer.Write("BLOCK:finally");
        writer.Write($"{performance}({_started!.Usage}, {_timeProvider!.Usage}, {_options!.Usage}, {_envelope.Usage}, {_logger.Usage});");
        writer.Write($"{logging}({_envelope.Usage}, {_logger.Usage});");
        writer.FinishBlock();
    }
}
