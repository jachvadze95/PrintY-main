using MediatR;
using Microsoft.EntityFrameworkCore;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.DTOs;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    //same as AddPrinterCommand

    public record AddPrinterFilament : IRequest<FilamentDTO>
    {
        public int PrinterId { get; init; }

        public int FilamentId { get; init; }
    }

    public class AddFilamentCommandHandler : IRequestHandler<AddPrinterFilament, FilamentDTO>
    {
        private readonly PrinterDbContext _context;
        public AddFilamentCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }
        public async Task<FilamentDTO> Handle(AddPrinterFilament request, CancellationToken cancellationToken)
        {
            var printer = await _context.Printers.SingleOrDefaultAsync(x => x.Id == request.PrinterId);

            if (printer == null)
            {
                throw new Exception();
            }

            if (printer.Filaments.Count == 5)
            {
                throw new Exception();
            }

            printer.Filaments.Add(new Filament()
            {

            });

            await _context.SaveChangesAsync(cancellationToken);
            return new FilamentDTO();
        }
    }
}
