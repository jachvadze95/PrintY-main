using PrintY.PrinterManager.Infrastructure.MappingProfile;
using PrintY.PrinterManager.Models.Entities;
using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.Models.DTOs
{
    public class FilamentDTO : IMapFrom<Filament>
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Manufacturer { get; set; } = null!;
        public string Color { get; set; } = null!;
        public int StockWeight { get; set; }
        public int Weight { get; set; }
        public FilamentMaterialType Material { get; set; }
    }
}
