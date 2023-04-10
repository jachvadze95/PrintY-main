using PrintY.PrinterManager.Infrastructure.Common.Models;

namespace PrintY.PrinterManager.Models.Entities
{
    public class Printer : EntityBase
    {
        public string Name { get; set; } = null!;
        public string Manufacturer { get; set; } = null!;
        public string Model { get; set; } = null!;
        public string SerialNumber { get; set; } = null!;
        public decimal NozzleSize { get; set; }

        public ICollection<Filament> Filaments { get; set; } = new List<Filament>();
    }
}
