using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PrintY.PrinterManager.Infrastructure.Persistence;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    public class AddPrinterCommandValidator : AbstractValidator<AddPrinterCommand>
    {
        private readonly PrinterDbContext _context;

        public AddPrinterCommandValidator(PrinterDbContext context)
        {
            _context = context;

            RuleFor(x => x.Name)
                .NotEmpty()
                .MaximumLength(50)
                .MustAsync(async (name, cancellation) => await IsNameUnique(name)).WithMessage("Printer with this name already exists");

            RuleFor(x => x.Manufacturer)
                .NotEmpty()
                .MaximumLength(50);

            RuleFor(x => x.Model)
                .NotEmpty()
                .MaximumLength(50);

            RuleFor(x => x.SerialNumber)
                .NotEmpty()
                .MaximumLength(50)
                .MustAsync(async (serial, cancellation) => await IsUniqueSerial(serial)).WithMessage("Printer with this serial number already exists");
        }

        private async Task<bool> IsUniqueSerial(string serial)
        {
            return await _context.Printers.AllAsync(x => x.SerialNumber != serial);
        }

        private async Task<bool> IsNameUnique(string name)
        {
            return await _context.Printers.AllAsync(x => x.Name != name);
        }


    }
}
