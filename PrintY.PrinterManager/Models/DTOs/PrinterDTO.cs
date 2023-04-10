using PrintY.PrinterManager.Infrastructure.MappingProfile;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.Models.DTOs
{
    public class PrinterDTO : IMapFrom<Printer>
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Manufacturer { get; set; } = null!;
        public string Model { get; set; } = null!;
        public string SerialNumber { get; set; } = null!;
        public decimal NozzleSize { get; set; }
    }
}
