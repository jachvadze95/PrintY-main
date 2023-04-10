using PrintY.PrinterManager.Infrastructure.Common.Models;
using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.Models.Entities
{
    public class Filament : EntityBase
    {
        public string Name { get; set; } = null!;
        public string Manufacturer { get; set; } = null!;
        public string Color { get; set; } = null!;
        public int StockWeight { get; set; }
        public int Weight { get; set; }
        public FilamentMaterial Material { get; set; }
    }
}
