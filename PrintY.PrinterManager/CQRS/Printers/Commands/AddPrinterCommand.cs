using FluentValidation;
using MediatR;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.DTOs;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    public record AddPrinterCommand : IRequest<PrinterDTO>
    {
        public string Name { get; set; } = null!;
        public string Manufacturer { get; set; } = null!;
        public string Model { get; set; } = null!;
        public string SerialNumber { get; set; } = null!;
        public decimal NozzleSize { get; set; }
    }


    public class AddPrinterCommandHandler : IRequestHandler<AddPrinterCommand, PrinterDTO>
    {
        private readonly PrinterDbContext _context;

        public AddPrinterCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }

        public async Task<PrinterDTO> Handle(AddPrinterCommand request, CancellationToken cancellationToken)
        {
            var printer = new Printer()
            {

            };

            _context.Printers.Add(printer);
            await _context.SaveChangesAsync(cancellationToken);

            return new PrinterDTO();
        }
    }
}
