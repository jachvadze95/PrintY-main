using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.Models.Entities
{
    public class Filament : EntityBase
    {
        public string Name { get; set; } = null!;
        public string Brand { get; set; } = null!;
        public string Color { get; set; } = null!;
        public decimal Diameter { get; set; }
        public int UsedWeight { get; set; }
        public int Weight { get; set; }
        public FilamentMaterialType Material { get; set; }
        public decimal Cost { get; set; }
        public int Temperature { get; set; }
        public int BedTemperature { get; set; }

        public Printer? Printer { get; set; }
        public int? PrinterId { get; set; }
    }
}
