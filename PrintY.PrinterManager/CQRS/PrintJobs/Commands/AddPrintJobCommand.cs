using MediatR;
using PrintY.PrinterManager.Infrastructure.Interfaces;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Infrastructure.Services;
using PrintY.PrinterManager.Models.Entities;
using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.CQRS.PrintJobs.Commands
{
    public record AddPrintJobCommand(string ModelUrl) : IRequest<int>;

    public class AddPrintJobCommandHandler : IRequestHandler<AddPrintJobCommand, int>
    {
        private readonly PrinterDbContext _context;
        private readonly ISlicerService _slicerService;
        public AddPrintJobCommandHandler(PrinterDbContext context, ISlicerService slicerService)
        {
            _context = context;
            _slicerService = slicerService;
        }

        public async Task<int> Handle(AddPrintJobCommand request, CancellationToken cancellationToken)
        {
            //get available printer for job
            var printer = new Printer()
            {
                Id = 1
            };

            //slice object
            var uniqueFileName = Guid.NewGuid() + ".gcode";
            await _slicerService.Execute(new PrusaSlicerCommand
            {
                InputFilePath = request.ModelUrl,
                OutputFilePath = uniqueFileName,
            }, cancellationToken);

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
