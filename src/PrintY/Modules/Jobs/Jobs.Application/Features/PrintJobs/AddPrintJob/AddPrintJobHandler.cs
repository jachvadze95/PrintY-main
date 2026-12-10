using BuildingBlocks.Application.Storage;
using BuildingBlocks.Domain.Results;
using Fleet.Contracts;
using Jobs.Application.PrintJobs;
using Jobs.Domain;
using Jobs.Domain.PrintJobs;
using Wolverine;

namespace Jobs.Application.Features.PrintJobs.AddPrintJob;

public static class AddPrintJobHandler
{
    /// <summary>
    /// The printer is checked through Fleet's <see cref="FindPrinter"/> query, never Fleet's tables; its not-found becomes
    /// <see cref="JobsErrors.PrinterNotFound"/> and any other failure passes through. Then the model file must exist.
    /// </summary>
    public static async Task<Result<PrintJobResponse>> HandleAsync(
        AddPrintJobCommand command,
        IMessageBus bus,
        IFileStorage storage,
        IPrintJobRepository printJobs,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(printJobs);

        // The validator checks this too; the handler does not rely on it.
        if (!AddPrintJobValidator.IsValidModelKey(command.ModelKey))
        {
            return JobsErrors.PrintJobModelKeyInvalid;
        }

        var found = await bus.InvokeAsync<Result<PrinterSummary>>(new FindPrinter(command.PrinterId), cancellationToken);
        if (found.IsFailure)
        {
            return found.Error.Type == ErrorType.NotFound ? JobsErrors.PrinterNotFound : found.Error;
        }

        var exists = await storage.ExistsAsync(command.ModelKey, cancellationToken);
        if (exists.IsFailure)
        {
            return exists.Error;
        }

        if (!exists.Value)
        {
            return JobsErrors.PrintJobModelFileNotFound;
        }

        var created = PrintJob.Create(found.Value.OrganizationId.ToDomain(), found.Value.Id.ToDomain(), command.ModelKey, command.Comment, clock);
        if (created.IsFailure)
        {
            return created.Error;
        }

        printJobs.Add(created.Value);
        return PrintJobResponse.From(created.Value);
    }
}
