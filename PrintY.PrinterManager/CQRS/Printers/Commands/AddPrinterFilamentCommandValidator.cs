using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PrintY.PrinterManager.Infrastructure.Persistence;

namespace PrintY.PrinterManager.CQRS.Printers.Commands
{
    public class AddPrinterFilamentCommandValidator: AbstractValidator<AddPrinterFilamentCommand>
    {
        private readonly PrinterDbContext _context;

        public AddPrinterFilamentCommandValidator(PrinterDbContext context)
        {
            _context = context;

            RuleFor(x => x.PrinterId)
                .NotNull();

            RuleFor(x => x.FilamentId)
                .NotNull();
        }
    }
}
