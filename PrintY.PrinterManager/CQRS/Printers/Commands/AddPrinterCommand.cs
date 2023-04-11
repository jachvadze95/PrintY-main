using MediatR;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    public record AddPrinterCommand : IRequest<int>
    {
        public string Name { get; set; } = null!;
        public string Manufacturer { get; set; } = null!;
        public string Model { get; set; } = null!;
        public string SerialNumber { get; set; } = null!;
        public decimal NozzleSize { get; set; }
    }


    public class AddPrinterCommandHandler : IRequestHandler<AddPrinterCommand, int>
    {
        private readonly PrinterDbContext _context;

        public AddPrinterCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }

        public async Task<int> Handle(AddPrinterCommand request, CancellationToken cancellationToken)
        {
            var printer = new Printer()
            {
                Manufacturer = request.Manufacturer,
                Model = request.Model,
                Name = request.Name,
                SerialNumber = request.SerialNumber,
                NozzleSize = request.NozzleSize
            };

            _context.Printers.Add(printer);
            await _context.SaveChangesAsync(cancellationToken);

            return printer.Id;
        }
    }
}
