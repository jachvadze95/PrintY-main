using PrintY.PrinterManager.Infrastructure.Common.Models;
using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.Models.Entities
{
    public class PrintJob : EntityBase
    {
        public Printer Printer { get; set; } = null!;
        public int PrinterId { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EstimatedEnd { get; set; }

        public string ModelPath { get; set; } = null!;
        public RuntimePrintStatus Status { get; set; }

        public string? Comment { get; set; }
    }
}
