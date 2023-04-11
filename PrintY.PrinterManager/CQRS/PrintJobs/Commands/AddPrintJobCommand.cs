using MediatR;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.Entities;
using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.CQRS.PrintJobs.Commands
{
    public record AddPrintJobCommand : IRequest<int>
    {
        public string ModelUrl { get; set; } = null!;
    }

    public class AddPrintJobCommandHandler : IRequestHandler<AddPrintJobCommand, int>
    {
        private readonly PrinterDbContext _context;
        public AddPrintJobCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }
        public async Task<int> Handle(AddPrintJobCommand request, CancellationToken cancellationToken)
        {
            //get available printer for job
            var printer = new Printer()
            {
                Id = 1
            };

            //slice object

            //Initiate Print


            var printJob = new PrintJob()
            {
                PrinterId = printer.Id,
                ModelPath = request.ModelUrl,
                Status = PrintJobStatus.Created,
                StartDate = DateTime.Now,
                EstimatedEnd = DateTime.Now.AddHours(1),//slicer should return estimated time
                Comment = "Testing"
            };

            _context.PrintJobs.Add(printJob);
            await _context.SaveChangesAsync(cancellationToken);

            return printJob.Id;
        }
    }
}
