using PrintY.PrinterManager.Infrastructure.Services;

namespace PrintY.PrinterManager.Infrastructure.Interfaces
{
    public interface ISlicerService
    {
        Task Execute(PrusaSlicerCommand command, CancellationToken cancellationToken = default);
    }
}