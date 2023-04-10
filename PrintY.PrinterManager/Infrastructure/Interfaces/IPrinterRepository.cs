using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.Infrastructure.Interfaces
{
    public interface IPrinterRepository
    {
        Task<int> AddPrinterAsync(Printer printer, CancellationToken cancellationToken = default);
    }
}
