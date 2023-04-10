using PrintY.PrinterManager.Models.Entities;
using PrintY.PrinterManager.Models.Enums;
using PrintY.PrinterManager.Infrastructure.MappingProfile;

namespace PrintY.PrinterManager.Models.DTOs
{
    public class PrintJobDTO : IMapFrom<PrintJob>
    {
        public int PrinterId { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EstimatedEnd { get; set; }

        public string ModelPath { get; set; } = null!;
        public RuntimePrintStatus Status { get; set; }

        public string? Comment { get; set; }
    }
}
