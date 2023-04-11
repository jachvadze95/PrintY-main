using MediatR;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Models.Entities;
using PrintY.PrinterManager.Models.Enums;

namespace PrintY.PrinterManager.CQRS.Filaments.Commands
{
    public record AddFilamentCommand : IRequest<int>
    {
        public string Name { get; set; } = null!;
        public string Color { get; set; } = null!;
        public string Brand { get; set; } = null!;
        public FilamentMaterialType Material { get; set; }
        public decimal Diameter { get; set; }
        public int Weight { get; set; }
        public int Temperature { get; set; }
        public int BedTemperature { get; set; }
        public decimal Cost { get; set; }
    }

    //request handler
    public class AddFilamentCommandHandler : IRequestHandler<AddFilamentCommand, int>
    {
        private readonly PrinterDbContext _context;
        public AddFilamentCommandHandler(PrinterDbContext context)
        {
            _context = context;
        }
        public async Task<int> Handle(AddFilamentCommand request, CancellationToken cancellationToken)
        {
            var entity = new Filament
            {
                Name = request.Name,
                Color = request.Color,
                Brand = request.Brand,
                Material = request.Material,
                Diameter = request.Diameter,
                Weight = request.Weight,
                Temperature = request.Temperature,
                BedTemperature = request.BedTemperature,
                Cost = request.Cost,
                UsedWeight = 0
            };

            _context.Filaments.Add(entity);
            await _context.SaveChangesAsync(cancellationToken);

            return entity.Id;
        }
    }
}
