using MediatR;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.DTOs;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    public record AddPrintJobCommand : IRequest<PrintJobDTO>
    {
        public int PrinterId { get; set; }
        public string ModelUrl { get; set; } = null!;
    }

    public class AddPrintJobCommandHandler : IRequestHandler<AddPrintJobCommand, PrintJobDTO>
    {
        private readonly PrinterDbContext _context;
        public AddPrintJobCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }
        public async Task<PrintJobDTO> Handle(AddPrintJobCommand request, CancellationToken cancellationToken)
        {

            var printJob = new PrintJob()
            {
            };
            _context.PrintJobs.Add(printJob);
            await _context.SaveChangesAsync(cancellationToken);
            return new PrintJobDTO();
        }
    }
}
