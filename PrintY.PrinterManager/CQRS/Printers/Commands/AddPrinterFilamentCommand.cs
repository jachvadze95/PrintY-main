using MediatR;
using Microsoft.EntityFrameworkCore;
using PrintY.PrinterManager.Infrastructure.Exceptions;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.DTOs;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    //same as AddPrinterCommand

    public record AddPrinterFilamentCommand : IRequest
    {
        public int PrinterId { get; init; }

        public int FilamentId { get; init; }
    }

    public class AddFilamentCommandHandler : IRequestHandler<AddPrinterFilamentCommand>
    {
        private readonly PrinterDbContext _context;
        private const  int MAX_FILAMENT_COUNT = 5;
        public AddFilamentCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }
        public async Task Handle(AddPrinterFilamentCommand request, CancellationToken cancellationToken)
        {
            var printer = await _context.Printers.SingleOrDefaultAsync(x => x.Id == request.PrinterId);

            if (printer == null)
            {
                throw new NotFoundException(nameof(Printer), request.PrinterId);
            }

            if (printer.Filaments.Count == MAX_FILAMENT_COUNT)
            {
                throw new ForbiddenActionException($"Can't add more filaments to Printer - ${request.PrinterId}");
            }

            var filament = await _context.Filaments.SingleOrDefaultAsync(x => x.Id == request.FilamentId);

            if (filament == null)
            {
                throw new NotFoundException(nameof(Filament), request.FilamentId);
            }

            printer.Filaments.Add(filament);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
